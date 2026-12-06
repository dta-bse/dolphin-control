// Copyright 2026 Dolphin Control contributors
// SPDX-License-Identifier: GPL-2.0-or-later
#include "DolphinQt/ControlDeckBridge.h"

#include <QCoreApplication>
#include <QDateTime>
#include <QDir>
#include <QFile>
#include <QFileInfo>
#include <QJsonDocument>
#include <QSaveFile>
#include <QUuid>
#include <utility>

#ifdef _WIN32
#include <windows.h>
#include <sddl.h>
#endif

namespace
{
bool WriteJson(const QString& path, const QJsonObject& object)
{
  QSaveFile file(path);
  if (!file.open(QIODevice::WriteOnly))
    return false;
  file.setPermissions(QFile::ReadOwner | QFile::WriteOwner);
  file.write(QJsonDocument(object).toJson(QJsonDocument::Compact));
  return file.commit();
}
}  // namespace

ControlDeckBridge::ControlDeckBridge(QObject* parent, const QString& config_dir, Handler handler)
    : QObject(parent), m_handler(std::move(handler))
{
  m_directory = QDir(config_dir).filePath(QStringLiteral("ControlDeck"));
  if (!QDir().mkpath(m_directory))
    return;
#ifdef _WIN32
  PSECURITY_DESCRIPTOR descriptor = nullptr;
  if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(L"D:P(A;OICI;FA;;;OW)(A;OICI;FA;;;SY)",
                                                            SDDL_REVISION_1, &descriptor, nullptr))
    return;
  const bool secured =
      SetFileSecurityW(reinterpret_cast<LPCWSTR>(m_directory.utf16()),
                       DACL_SECURITY_INFORMATION | PROTECTED_DACL_SECURITY_INFORMATION,
                       descriptor) != FALSE;
  LocalFree(descriptor);
  if (!secured)
    return;
#else
  if (!QFile::setPermissions(m_directory, QFile::ReadOwner | QFile::WriteOwner | QFile::ExeOwner))
    return;
#endif
  m_endpoint_path = QDir(m_directory).filePath(QStringLiteral("endpoint.json"));
  m_token = QUuid::createUuid().toString(QUuid::WithoutBraces) +
            QUuid::createUuid().toString(QUuid::WithoutBraces);
  // Per-instance queues prevent old requests from executing after an emulator restart.
  m_directory = QDir(m_directory).filePath(QUuid::createUuid().toString(QUuid::Id128));
  if (!QDir().mkpath(m_directory))
    return;
  const QJsonObject description{{QStringLiteral("protocol"), 1},
                                {QStringLiteral("transport"), QStringLiteral("local-file-queue")},
                                {QStringLiteral("directory"), m_directory},
                                {QStringLiteral("pid"), QCoreApplication::applicationPid()},
                                {QStringLiteral("token"), m_token}};
  if (!WriteJson(m_endpoint_path, description))
    return;

  connect(&m_timer, &QTimer::timeout, this, [this] {
    const auto files =
        QDir(m_directory)
            .entryInfoList({QStringLiteral("*.request.json"), QStringLiteral("*.response.json")},
                           QDir::Files, QDir::Time);
    int handled = 0;
    for (const auto& info : files)
    {
      if (info.lastModified().secsTo(QDateTime::currentDateTimeUtc()) > 30)
      {
        QFile::remove(info.absoluteFilePath());
        continue;
      }
      if (!info.fileName().endsWith(QStringLiteral(".request.json")) || ++handled > 16)
        continue;
      QFile request_file(info.absoluteFilePath());
      if (!request_file.open(QIODevice::ReadOnly))
        continue;
      const auto document = QJsonDocument::fromJson(request_file.read(65537));
      request_file.close();
      QFile::remove(info.absoluteFilePath());
      const auto request = document.object();
      QJsonObject reply;
      const auto expires = request.value(QStringLiteral("expires_at")).toDouble();
      const auto now = static_cast<double>(QDateTime::currentMSecsSinceEpoch());
      if (info.size() > 65536 || !document.isObject() ||
          request.value(QStringLiteral("token")).toString() != m_token)
        reply = {{QStringLiteral("error"), QStringLiteral("Unauthorized request")}};
      else if (expires < now || expires > now + 10000)
        reply = {{QStringLiteral("error"), QStringLiteral("Expired request")}};
      else
        reply = m_handler(request.value(QStringLiteral("method")).toString(),
                          request.value(QStringLiteral("params")).toObject());
      reply.insert(QStringLiteral("id"), request.value(QStringLiteral("id")));
      const QString response = info.absoluteFilePath().left(info.absoluteFilePath().size() - 13) +
                               QStringLiteral(".response.json");
      WriteJson(response, reply);
    }
  });
  m_timer.start(50);
}

ControlDeckBridge::~ControlDeckBridge()
{
  m_timer.stop();
  QFile endpoint(m_endpoint_path);
  if (endpoint.open(QIODevice::ReadOnly) && QJsonDocument::fromJson(endpoint.readAll())
                                                    .object()
                                                    .value(QStringLiteral("token"))
                                                    .toString() == m_token)
  {
    endpoint.close();
    endpoint.remove();
  }
  // This directory contains protocol files only, never emulator user data.
  const auto files =
      QDir(m_directory)
          .entryList({QStringLiteral("*.request.json"), QStringLiteral("*.response.json")},
                     QDir::Files);
  for (const auto& file : files)
    QFile::remove(QDir(m_directory).filePath(file));
  QDir().rmdir(m_directory);
}
