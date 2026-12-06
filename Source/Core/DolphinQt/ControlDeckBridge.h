// Copyright 2026 Dolphin Control contributors
// SPDX-License-Identifier: GPL-2.0-or-later
#pragma once

#include <QJsonObject>
#include <QObject>
#include <QString>
#include <QTimer>
#include <functional>

// Local, per-user RPC. Requests run on the owning Qt thread, never through input injection.
class ControlDeckBridge final : public QObject
{
public:
  using Handler = std::function<QJsonObject(const QString&, const QJsonObject&)>;
  ControlDeckBridge(QObject* parent, const QString& config_dir, Handler handler);
  ~ControlDeckBridge() override;

private:
  QTimer m_timer;
  QString m_directory;
  QString m_endpoint_path;
  QString m_token;
  Handler m_handler;
};
