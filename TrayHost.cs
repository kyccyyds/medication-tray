using System;
using System.ComponentModel;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace MedicationTray
{
    internal sealed class TrayHost : ApplicationContext
    {
        private readonly TrackerWindow window;
        private readonly NotifyIcon trayIcon;
        private readonly ContextMenuStrip trayMenu;
        private readonly Icon appIcon;
        private readonly RegisteredWaitHandle activationWait;
        private readonly RegisteredWaitHandle exitWait;
        private Rectangle menuAnchor;
        private Rectangle lastAnchor;
        private bool stopping;

        public TrayHost(Tracker tracker, StartupPreferences startup, EventWaitHandle activation,
            EventWaitHandle exit, bool openOnLaunch)
        {
            window = new TrackerWindow(tracker, startup);
            window.ShowInTaskbar = false;
            window.FormClosing += OnWindowClosing;
            window.FormClosed += OnWindowClosed;
            if (window.Handle == IntPtr.Zero)
                throw new InvalidOperationException("无法初始化托盘窗口。");

            appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)
                ?? (Icon)SystemIcons.Application.Clone();
            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("打开记录", null, OpenFromMenu);
            trayMenu.Items.Add("退出", null, delegate { ExitThread(); });
            trayMenu.Opening += OnMenuOpening;

            trayIcon = new NotifyIcon
            {
                Icon = appIcon,
                Text = "吃药记录",
                ContextMenuStrip = trayMenu,
                Visible = true
            };
            trayIcon.MouseClick += OnTrayClick;
            activationWait = ThreadPool.RegisterWaitForSingleObject(activation, OnActivation, null,
                Timeout.Infinite, false);
            exitWait = ThreadPool.RegisterWaitForSingleObject(exit, OnExitRequested, null,
                Timeout.Infinite, true);
            if (openOnLaunch || startup.NeedsSetup)
                Application.Idle += OpenOnIdle;
        }

        private void OpenOnIdle(object sender, EventArgs e)
        {
            Application.Idle -= OpenOnIdle;
            OpenAtLastAnchor();
        }

        private void OnActivation(object state, bool timedOut)
        {
            PostToWindow(OpenAtLastAnchor);
        }

        private void OnExitRequested(object state, bool timedOut)
        {
            PostToWindow(delegate {
                if (!stopping)
                    ExitThread();
            });
        }

        private void OnTrayClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
                return;

            if (window.Visible)
                window.Hide();
            else
                OpenAt(AnchorAt(Cursor.Position));
        }

        private void OnMenuOpening(object sender, CancelEventArgs e)
        {
            menuAnchor = AnchorAt(Cursor.Position);
        }

        private void OpenFromMenu(object sender, EventArgs e)
        {
            PostToWindow(delegate { OpenAt(menuAnchor); });
        }

        private void OpenAtLastAnchor()
        {
            if (lastAnchor.IsEmpty)
            {
                Rectangle workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
                OpenAt(AnchorAt(new Point(workArea.Right - 18, workArea.Bottom - 1)));
            }
            else
            {
                OpenAt(lastAnchor);
            }
        }

        private void OpenAt(Rectangle anchor)
        {
            if (stopping)
                return;
            lastAnchor = anchor;
            window.OpenAt(anchor);
        }

        private static Rectangle AnchorAt(Point point)
        {
            return new Rectangle(point.X - 12, point.Y - 12, 24, 24);
        }

        private void PostToWindow(MethodInvoker action)
        {
            try
            {
                window.BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // The window no longer has a handle during shutdown.
            }
        }

        private void OnWindowClosing(object sender, FormClosingEventArgs e)
        {
            if (!stopping && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                window.Hide();
            }
        }

        private void OnWindowClosed(object sender, FormClosedEventArgs e)
        {
            if (!stopping)
                ExitThread();
        }

        private void ReleaseResources()
        {
            if (stopping)
                return;

            stopping = true;
            Application.Idle -= OpenOnIdle;
            activationWait.Unregister(null);
            exitWait.Unregister(null);
            trayIcon.Visible = false;
            trayIcon.Dispose();
            trayMenu.Dispose();
            appIcon.Dispose();
            window.Dispose();
        }

        protected override void ExitThreadCore()
        {
            ReleaseResources();
            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                ReleaseResources();
            base.Dispose(disposing);
        }
    }
}
