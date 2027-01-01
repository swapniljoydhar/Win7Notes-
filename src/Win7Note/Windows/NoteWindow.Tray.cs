using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Win7Note
{
    public sealed partial class NoteWindow
    {
        void BuildTray()
        {
            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add(Item("&Open Win7Note", Keys.None, delegate { ShowMainWindow(); }));
            trayMenu.Items.Add(Item("&New scratchpad", Keys.None, delegate { ShowNewScratch(); }));
            trayMenu.Items.Add(Item("New &sticky note", Keys.None, delegate { NewStickyNote(); }));
            trayMenu.Items.Add(new ToolStripSeparator());
            startWithWindowsItem = Item("Start with &Windows", Keys.None, delegate { ToggleStartWithWindows(); });
            startWithWindowsItem.Checked = StartupRegistrar.IsEnabled();
            trayMenu.Items.Add(startWithWindowsItem);
            floatingBarItem = Item("&Restore floating bar", Keys.None, delegate { ToggleFloatingBar(); });
            UpdateBarMenuItem();
            trayMenu.Items.Add(floatingBarItem);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(Item("E&xit", Keys.None, delegate { ExitApplication(); }));
            if (Program.SuppressTray) return;

            trayIcon = new NotifyIcon();
            trayIcon.Icon = CreateNoteIcon();
            trayIcon.Text = "Win7Note";
            trayIcon.ContextMenuStrip = trayMenu;
            trayIcon.DoubleClick += delegate { ToggleMainWindow(); };
            trayIcon.Visible = true;
        }

        void ToggleStartWithWindows()
        {
            SetStartWithWindows(!StartupRegistrar.IsEnabled());
        }

        void SetStartWithWindows(bool enabled)
        {
            try
            {
                if (enabled) StartupRegistrar.Enable(Application.ExecutablePath, dataDirectory);
                else if (!StartupRegistrar.Disable()) throw new IOException("Windows refused to remove the startup entry.");
                if (startWithWindowsItem != null) startWithWindowsItem.Checked = enabled;
                settings.StartupDecided = true;
                sessionDirty = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not update the Windows startup entry.\n\n" + ex.Message, "Startup", MessageBoxButtons.OK, MessageBoxIcon.Error);
                if (startWithWindowsItem != null) startWithWindowsItem.Checked = StartupRegistrar.IsEnabled();
            }
        }

        void UpdateBarMenuItem()
        {
            if (floatingBarItem != null)
                floatingBarItem.Text = settings.ShowBar ? "&Hide floating bar" : "&Restore floating bar";
        }

        void ToggleFloatingBar()
        {
            settings.ShowBar = !settings.ShowBar;
            if (settings.ShowBar) ShowFloatingBar();
            else if (floatingBar != null) floatingBar.Hide();
            UpdateBarMenuItem();
            sessionDirty = true;
        }

        void HideBarToTray()
        {
            settings.ShowBar = false;
            if (floatingBar != null) floatingBar.Hide();
            UpdateBarMenuItem();
            sessionDirty = true;
        }

        void ShowFloatingBar()
        {
            if (floatingBar == null) CreateFloatingBar();
            PositionBar();
            floatingBar.Show();
        }

        void CreateFloatingBar()
        {
            floatingBar = new FloatingBar();
            floatingBar.NewNoteClicked = delegate { ShowNewScratch(); };
            floatingBar.QuickOpenClicked = delegate { ShowQuickOpen(); };
            floatingBar.ToggleWindowClicked = delegate { ToggleMainWindow(); };
            floatingBar.MenuRequested = delegate { trayMenu.Show(Cursor.Position); };
            floatingBar.HideBarClicked = delegate { HideBarToTray(); };
            floatingBar.ThemeToggleClicked = delegate { SetTheme(UseDarkTheme() ? "Light" : "Dark"); };
            floatingBar.StickyClicked = delegate { NewStickyNote(); };
            floatingBar.PositionCommitted = delegate
            {
                settings.BarX = floatingBar.Left;
                settings.BarY = floatingBar.Top;
                sessionDirty = true;
            };
            floatingBar.TopMostToggleClicked = delegate
            {
                settings.BarAlwaysOnTop = !settings.BarAlwaysOnTop;
                floatingBar.SetTopMost(settings.BarAlwaysOnTop);
                sessionDirty = true;
            };
            floatingBar.SetTopMost(settings.BarAlwaysOnTop);
        }

        void PositionBar()
        {
            bool hasSavedPosition = !(settings.BarX == -1 && settings.BarY == -1);
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            if (hasSavedPosition)
                area = Screen.FromPoint(new Point(settings.BarX, settings.BarY)).WorkingArea;
            int x = hasSavedPosition ? settings.BarX : area.X + Math.Max(0, (area.Width - floatingBar.Width) / 2);
            int y = hasSavedPosition ? settings.BarY : area.Top + 8;
            x = Math.Max(area.Left, Math.Min(x, area.Right - floatingBar.Width));
            y = Math.Max(area.Top, Math.Min(y, area.Bottom - floatingBar.Height));
            floatingBar.SetBounds(x, y, floatingBar.Width, floatingBar.Height);
        }

        public void ShowMainWindow()
        {
            suppressShow = false;
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Show();
            Activate();
        }

        void ToggleMainWindow()
        {
            if (Visible) Hide();
            else ShowMainWindow();
        }

        public void ShowNewScratch()
        {
            ShowMainWindow();
            NewScratch("");
        }

        void ExitApplication()
        {
            exitRequested = true;
            Close();
        }

        protected override void SetVisibleCore(bool value)
        {
            if (suppressShow && value)
            {
                value = false;
                if (!IsHandleCreated) CreateHandle();
            }
            base.SetVisibleCore(value);
        }
    }
}
