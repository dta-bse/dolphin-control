// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DolphinPanel
{
    // Follow Dolphin's built-in Windows palette instead of maintaining a separate dashboard theme.
    static class PanelTheme
    {
        internal static bool? TestDark;
        static readonly bool dolphinDark=ReadDark();
        public static bool Dark {get{return TestDark.HasValue?TestDark.Value:dolphinDark;}}
        static bool ReadDark()
        {
            var qt=new Ini(Path.Combine(Store.Config,"Qt.ini"));int style;
            if(Int32.TryParse(qt.Get("userstyle","styletype","0"),out style))
            {if(style==2)return true;if(style==1)return false;}
            try{using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))return key!=null && Convert.ToInt32(key.GetValue("AppsUseLightTheme",1))==0;}catch{return false;}
        }
        public static Color Window {get{return Dark?Color.FromArgb(32,32,32):SystemColors.Control;}}
        public static Color Base {get{return Dark?Color.FromArgb(32,32,32):SystemColors.Window;}}
        public static Color Button {get{return Dark?Color.FromArgb(48,48,48):SystemColors.Control;}}
        public static Color Text {get{return Dark?Color.FromArgb(220,220,220):SystemColors.ControlText;}}
        public static Color Muted {get{return Dark?Color.FromArgb(160,160,160):SystemColors.GrayText;}}
        public static Color Border {get{return Dark?Color.FromArgb(90,90,90):SystemColors.ControlDark;}}
        public static Color Highlight {get{return SystemColors.Highlight;}}
        public static Color HighlightText {get{return SystemColors.HighlightText;}}
        public static Color ParentBackground(Control control)
        {
            for(Control parent=control.Parent;parent!=null;parent=parent.Parent)
            {var card=parent as DeckCard;if(card!=null)return card.Fill;if(parent.BackColor.A==255)return parent.BackColor;}
            return Window;
        }
        public static void Apply(Control control)
        {
            var card=control as DeckCard;
            if(card!=null){card.Fill=Window;card.Border=Border;card.Hero=false;}
            control.BackColor=(control is TextBox || control is ListBox || control is NumericUpDown || control is ComboBox)?Base:Window;
            control.ForeColor=Text;
            if(control is Label && control.Font.Size<10)control.ForeColor=Muted;
            var combo=control as ComboBox;if(combo!=null)combo.FlatStyle=FlatStyle.Standard;
            foreach(Control child in control.Controls)Apply(child);
        }
    }
}
