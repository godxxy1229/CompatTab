using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace CompatTab
{
    // Like the test MessageBox, this only participates in the installer test build.
    // A fixture can supply a work area for one parked form without changing the desktop.
    internal sealed class Screen
    {
        internal readonly Rectangle WorkingArea;

        internal Screen(Rectangle area) { WorkingArea = area; }

        internal static Screen FromControl(SetupForm form)
        {
            return form.Tag as Screen ?? new Screen(System.Windows.Forms.Screen.FromControl(form).WorkingArea);
        }
    }

    internal sealed class SetupUi
    {
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        readonly SetupForm form;
        readonly Action<bool, string> check;
        readonly Button primary, remove, close, options;
        readonly ComboBox languages;
        readonly CheckBox ieOption;
        readonly Panel content;

        SetupUi(SetupForm form, Action<bool, string> check)
        {
            this.form = form;
            this.check = check;
            primary = Field<Button>("primary");
            remove = Field<Button>("remove");
            close = Field<Button>("close");
            options = Field<Button>("options");
            languages = Field<ComboBox>("languages");
            ieOption = Field<CheckBox>("ieOption");
            content = Field<Panel>("content");
        }

        T Field<T>(string name)
        {
            return (T)typeof(SetupForm).GetField(name, Hidden).GetValue(form);
        }

        // Exercise WinForms' own keyboard routing without sending keys to the desktop.
        bool Press(Keys key)
        {
            bool page = key == Keys.PageUp || key == Keys.PageDown;
            var method = typeof(SetupForm).GetMethod(page ? "ProcessCmdKey" : "ProcessDialogKey", Hidden);
            return (bool)method.Invoke(form, page ? new object[] { new Message(), key } : new object[] { key });
        }

        void TabTo(Control expected, bool reverse = false)
        {
            check(Press(reverse ? Keys.Shift | Keys.Tab : Keys.Tab) && form.ActiveControl == expected,
                (reverse ? "Shift+Tab" : "Tab") + " reaches " + expected.Text);
        }

        void Install(SetupTarget target, Action<SetupForm> waitForIdle)
        {
            var text = Field<SetupText>("text");
            check(form.ActiveControl == primary && form.AcceptButton == primary && form.CancelButton == close,
                "initial keyboard actions");
            SetWorkArea(640, 880, 250);
            Refresh();
            check(!remove.Visible && Fits(primary) && Fits(close) && !form.HorizontalScroll.Visible,
                "fresh setup fits without reserving a place for Remove");
            Rectangle start = primary.Bounds, closeBounds = close.Bounds;
            // Hold the worker at its first read. Even a fast machine must see the busy state.
            var open = target.OpenPayload;
            int reads = 0;
            using (var resume = new ManualResetEventSlim())
            {
                target.OpenPayload = () =>
                {
                    Interlocked.Increment(ref reads);
                    if (!resume.Wait(15000)) throw new TimeoutException("Waiting for keyboard checks");
                    return open();
                };
                try
                {
                    MessageBox.Last = null;
                    check(Press(Keys.Enter) && Field<bool>("busy") && primary.Text == text[SetupMessage.Working],
                        "Enter starts installation");
                    check(!primary.Enabled && !remove.Enabled && !close.Enabled && !options.Enabled &&
                        !ieOption.Enabled && !languages.Enabled && form.AcceptButton == null, "busy disables actions");
                    Press(Keys.Enter);
                    Press(Keys.Escape);
                    check(form.Visible && primary.Bounds == start && close.Bounds == closeBounds && MessageBox.Last == null,
                        "busy keeps buttons in place and ignores Enter and Escape");
                }
                finally
                {
                    resume.Set();
                    waitForIdle(form);
                    target.OpenPayload = open;
                }
            }
            check(reads == 1 && MessageBox.Last == null, "repeated Enter starts just one installation without a dialog");
            check(!primary.Visible && close.Enabled && close.Bounds == closeBounds && form.ActiveControl == close &&
                form.AcceptButton == close && Field<Label>("stateTitle").Text == text[SetupMessage.DoneTitle],
                "completion keeps Close in place and gives it focus");
            check(Press(Keys.Enter) && !form.Visible, "Enter dismisses completion");
        }

        Rectangle SetWorkArea(int width, int height, int percent)
        {
            // Model the space left at this display scale in the test process's own DPI units.
            float factor;
            using (var graphics = form.CreateGraphics()) factor = graphics.DpiX / 96f * 100 / percent;
            var work = new Rectangle(0, 0, (int)(width * factor), (int)(height * factor));
            form.Tag = new Screen(work);
            return work;
        }

        bool Fits(Button button)
        {
            Size caption = TextRenderer.MeasureText(button.Text, button.Font);
            return button.Visible && button.Enabled && form.ClientRectangle.Contains(button.Bounds) &&
                button.ClientSize.Width >= caption.Width && button.ClientSize.Height >= caption.Height;
        }

        void SetTextSize(float points)
        {
            if (form.Font.SizeInPoints != points)
                typeof(SetupForm).GetMethod("SetTextSize", Hidden).Invoke(form, new object[] { points });
        }

        void Layout(int width, int height, int percent, float points = 9f)
        {
            Rectangle work = SetWorkArea(width, height, percent);
            for (int i = 0; i < SetupText.LanguageNames.Length; i++)
            {
                languages.SelectedIndex = i;
                SetTextSize(points);
                string name = SetupText.LanguageNames[i] + " " + width + "px " + percent + "% " + points + "pt ";
                check(languages.IsHandleCreated && languages.SelectedIndex == i &&
                    languages.Text == SetupText.LanguageNames[i], name + "selected language has a visible label");
                form.ActiveControl = options;
                check(Press(Keys.Enter) && ieOption.Visible && form.ActiveControl == options, name + "opens options");
                check(form.Width <= work.Width && form.Height <= work.Height && !form.HorizontalScroll.Visible &&
                    !form.VerticalScroll.Visible && content.VerticalScroll.Visible && !content.HorizontalScroll.Visible,
                    name + "only content scrolls vertically");
                check(content.ClientRectangle.Contains(options.Bounds) && content.ClientRectangle.Contains(ieOption.Bounds) &&
                    content.ClientRectangle.Contains(Field<Label>("ieHint").Bounds), name + "reveals IE11 and its hint");
                check(ieOption.Font.SizeInPoints == points && options.Height >= TextRenderer.MeasureText(options.Text, options.Font).Height &&
                    ieOption.Height >= TextRenderer.MeasureText(ieOption.Text, ieOption.Font, new Size(ieOption.Width, 0),
                        TextFormatFlags.WordBreak).Height, name + "options fit at the requested text size");
                var text = new SetupText(i);
                check(content.Bottom <= remove.Top && (remove.Right < primary.Left || remove.Bottom < primary.Top) &&
                    (primary.Right < close.Left || primary.Bottom < close.Top) &&
                    Fits(remove) && Fits(primary) && Fits(close) && remove.Text == text[SetupMessage.Remove] &&
                    primary.Text == text[SetupMessage.Reinstall] && close.Text == text[SetupMessage.Close] &&
                    form.AcceptButton == close, name + "maintenance actions fit and default to Close");
                check(languages.Width >= TextRenderer.MeasureText(languages.Text, languages.Font).Width + SystemInformation.VerticalScrollBarWidth &&
                    !languages.Bounds.IntersectsWith(Field<Label>("title").Bounds) &&
                    !languages.Bounds.IntersectsWith(Field<Label>("subtitle").Bounds) &&
                    Field<Label>("stateTitle").Bottom <= Field<Label>("stateDetail").Top, name + "headings fit");
                ScrollToPath(name);
                check(Press(Keys.Enter) && !ieOption.Visible && form.ActiveControl == options, name + "folds options");
                TabTo(languages, true);
                int top = Field<Panel>("header").Top + languages.Top;
                check(top >= 0 && top + languages.Height <= content.ClientSize.Height, name + "focused language list is in view");
            }
        }

        void ScrollToPath(string name)
        {
            var footer = Field<Label>("footer");
            int y = content.AutoScrollPosition.Y;
            Rectangle action = primary.Bounds;
            check(Press(Keys.PageUp) && content.AutoScrollPosition.Y > y, name + "Page Up");
            // The checkout directory determines how many lines the path needs.
            do
            {
                y = content.AutoScrollPosition.Y;
                if (!Press(Keys.PageDown) || content.AutoScrollPosition.Y >= y) break;
            }
            while (footer.Bottom > content.ClientSize.Height);
            check(content.AutoScrollPosition.Y < y && footer.Bottom <= content.ClientSize.Height &&
                footer.Height >= footer.GetPreferredSize(new Size(footer.Width, 0)).Height && primary.Bounds == action,
                name + "Page Down reaches the end of the path without moving the buttons");
        }

        void Refresh()
        {
            typeof(SetupForm).GetMethod("RefreshStatus", Hidden).Invoke(form, null);
        }

        // An interrupted install can have a versioned viewer but no Windows Apps entry.
        internal static void RetryRepair(SetupTarget target, Func<Installer, int, SetupForm> offscreen,
            Action<SetupForm> waitForIdle, Action<bool, string> check)
        {
            using (target.Root)
            {
                var installer = new Installer(target);
                Directory.CreateDirectory(target.Folder);
                using (var payload = target.OpenPayload())
                using (var file = File.Create(installer.AppPath)) payload.CopyTo(file);
                using (var form = offscreen(installer, 0))
                using (var scan = File.Open(installer.AppPath, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    var ui = new SetupUi(form, check);
                check(form.AcceptButton == ui.primary && form.ActiveControl == ui.primary &&
                    ui.Field<SetupStatus>("status").InstalledVersion == Installer.CurrentVersion &&
                        !ui.ieOption.Checked, "repair starts with the viewer version and IE11 off");
                    ui.options.PerformClick();
                    ui.ieOption.Checked = true;
                    bool retried = false;
                    MessageBox.BeforeRetry = () =>
                    {
                        retried = ui.Field<SetupStatus>("status").InstalledVersion == null;
                        scan.Dispose();
                        ui.Refresh();
                    };
                    try { ui.primary.PerformClick(); waitForIdle(form); }
                    finally { MessageBox.BeforeRetry = null; }
                    SetupStatus result = installer.GetStatus();
                    check(retried && result.State == SetupState.Installed && result.HasIeMode && ui.ieOption.Checked,
                        "repair keeps an explicit IE11 choice across a temporarily unreadable version");
                }
            }
        }

        void CancelUpdate(SetupTarget target, Action<SetupForm> waitForIdle, string version, bool afterVerification = false)
        {
            const string original = "1.1.6";
            var text = Field<SetupText>("text");
            var open = target.OpenPayload;
            int reads = 0;
            using (var apps = target.Root.OpenSubKey(Installer.AppsKey, true))
            {
                apps.SetValue("DisplayVersion", original);
                Refresh();
                ieOption.Checked = false;
                form.ActiveControl = primary;
                target.OpenPayload = () =>
                {
                    Interlocked.Increment(ref reads);
                    if (!afterVerification) apps.SetValue("DisplayVersion", version);
                    throw new SetupException(SetupCode.AppRunning);
                };
                // The mock returns Cancel without reactivating the form. Change the version
                // after the worker's status was read, just as the dialog is about to open.
                EventHandler change = (sender, args) => { if (primary.Enabled) apps.SetValue("DisplayVersion", version); };
                if (afterVerification) primary.EnabledChanged += change;
                try
                {
                    MessageBox.Last = null;
                    primary.PerformClick();
                    waitForIdle(form);
                    bool installed = version == ReleaseInfo.Version;
                    Version current = Field<SetupStatus>("status").InstalledVersion;
                    check(MessageBox.Last == text[SetupMessage.AppRunning] && reads == 1 && primary.Enabled &&
                        current != null && current.ToString(3) == version &&
                        primary.Text == text[installed ? SetupMessage.Reinstall : SetupMessage.Update], "Cancel shows version " + version);
                    if (version == original)
                        check(form.ActiveControl == primary && !ieOption.Checked && Field<bool?>("ieChoice") == false,
                            "Cancel keeps the unchanged Update focused and preserves the IE11 choice");
                    else
                        check(form.ActiveControl == close && form.CancelButton == close && ieOption.Checked &&
                            form.AcceptButton == (installed ? close : primary) &&
                            Press(Keys.Enter) && !form.Visible && reads == 1,
                            "Enter after Cancel dismisses setup without acting on version " + version);
                }
                finally
                {
                    primary.EnabledChanged -= change;
                    target.OpenPayload = open;
                    apps.SetValue("DisplayVersion", ReleaseInfo.Version);
                }
            }
        }

        void RetryUpdate(SetupTarget target, Action<SetupForm> waitForIdle, bool changed)
        {
            var text = Field<SetupText>("text");
            var open = target.OpenPayload;
            int reads = 0;
            using (var apps = target.Root.OpenSubKey(Installer.AppsKey, true))
            {
                apps.SetValue("DisplayVersion", "1.1.6");
                Refresh();
                check(form.AcceptButton == primary && primary.Text == text[SetupMessage.Update], "update is the default action");
                ieOption.Checked = false;
                target.OpenPayload = () =>
                {
                    if (Interlocked.Increment(ref reads) == 1) throw new SetupException(SetupCode.AppRunning);
                    return open();
                };
                // The other setup finishes while Retry is open, without reactivating the form.
                MessageBox.Last = null;
                MessageBox.BeforeRetry = () => { if (changed) apps.SetValue("DisplayVersion", ReleaseInfo.Version); };
                try { primary.PerformClick(); waitForIdle(form); }
                finally { target.OpenPayload = open; MessageBox.BeforeRetry = null; }
            }
            check(MessageBox.Last == text[SetupMessage.AppRunning], "file in use offers retry");
            if (changed)
                check(reads == 1 && ieOption.Checked && primary.Text == text[SetupMessage.Reinstall] &&
                    form.ActiveControl == close && form.AcceptButton == close && !Field<System.Windows.Forms.Timer>("autoClose").Enabled,
                    "retry shows the concurrent update without replaying the old IE choice");
            else
                check(reads == 2 && !ieOption.Checked && Field<Label>("stateTitle").Text == text[SetupMessage.DoneTitle],
                    "unchanged update retries once with the explicit IE choice");
        }

        void RetryRemoval(SetupTarget target, Action<SetupForm> waitForIdle)
        {
            var text = Field<SetupText>("text");
            using (var apps = target.Root.OpenSubKey(Installer.AppsKey, true))
            using (var mutex = new Mutex(false, target.LockName))
            {
                apps.SetValue("DisplayVersion", "1.1.6");
                Refresh();
                if (!mutex.WaitOne(0)) throw new InvalidOperationException("Test setup already busy");
                bool held = true;
                MessageBox.ConfirmRemoval = form;
                MessageBox.BeforeRetry = () =>
                {
                    bool wasFocused = form.ActiveControl == remove;
                    apps.SetValue("DisplayVersion", ReleaseInfo.Version);
                    mutex.ReleaseMutex();
                    held = false;
                    Refresh();
                    check(wasFocused && remove.Enabled && form.ActiveControl == close,
                        "reactivation during Retry moves focus off Remove when the installation changes");
                };
                try { remove.PerformClick(); waitForIdle(form); }
                finally
                {
                    if (held) mutex.ReleaseMutex();
                    MessageBox.BeforeRetry = null;
                    MessageBox.ConfirmRemoval = null;
                }
                check(!held && MessageBox.Last == text[SetupMessage.SetupBusy] && remove.Enabled &&
                    primary.Text == text[SetupMessage.Reinstall] && form.ActiveControl == close,
                    "retry cannot remove the new installation with the old confirmation");
            }
        }

        void Reinstall(SetupTarget target, Action<SetupForm> waitForIdle)
        {
            var text = Field<SetupText>("text");
            // Another setup completes while Update has focus. A later deliberate focus must still work.
            using (var apps = target.Root.OpenSubKey(Installer.AppsKey, true))
            {
                apps.SetValue("DisplayVersion", "1.1.6");
                Refresh();
                form.ActiveControl = primary;
                apps.SetValue("DisplayVersion", ReleaseInfo.Version);
                Refresh();
            }
            check(form.ActiveControl == close && form.AcceptButton == close && form.CancelButton == close &&
                primary.Visible && primary.Enabled && primary.Text == text[SetupMessage.Reinstall],
                "a completed update moves focus to Close with Reinstall available");
            TabTo(primary, true);
            SetWorkArea(800, 875, 250);
            SetTextSize(16f);
            Refresh();
            Rectangle closeBounds = close.Bounds;
            check(content.ClientRectangle.Contains(Field<Label>("stateTitle").Bounds),
                "large text leaves the installation status in view");
            MessageBox.Last = null;
            check(form.ActiveControl == primary && Press(Keys.Enter), "Enter honors an explicitly focused Reinstall");
            waitForIdle(form);
            check(close.Bounds == closeBounds && content.ClientRectangle.Contains(Field<Label>("stateDetail").Bounds),
                "large text keeps Close in place and reveals the return-to-Chrome instruction");
            check(MessageBox.Last == null && Field<Label>("stateTitle").Text == text[SetupMessage.DoneTitle] &&
                form.ActiveControl == close && !primary.Visible &&
                Field<System.Windows.Forms.Timer>("autoClose").Enabled == !SetupForm.ScreenReaderPresent,
                "keyboard reinstall uses the usual completion and auto-close policy");
        }

        void Installed(SetupTarget target, Action<SetupForm> waitForIdle)
        {
            TabTo(primary, true);
            TabTo(close);
            TabTo(languages);
            TabTo(options);
            check(Press(Keys.Enter) && ieOption.Visible, "options expand from the keyboard");
            TabTo(ieOption);
            TabTo(remove);
            TabTo(primary);
            TabTo(remove, true);
            TabTo(ieOption, true);
            TabTo(options, true);
            check(Press(Keys.Enter) && !ieOption.Visible, "options collapse from the keyboard");
            TabTo(remove);

            Layout(1024, 680, 200);
            Layout(860, 700, 250);
            Layout(640, 880, 250);
            Layout(800, 1200, 250, 16f);

            var open = target.OpenPayload;
            target.OpenPayload = () => null;
            try
            {
                primary.PerformClick();
                waitForIdle(form);
                check(MessageBox.Last == Field<SetupText>("text")[SetupMessage.PackageDamaged] &&
                    primary.Enabled && form.ActiveControl == primary, "failure restores focus to the failed action");
            }
            finally { target.OpenPayload = open; }
        }

        void AcceptRemoval(Action<SetupForm> waitForIdle)
        {
            MessageBox.ConfirmRemoval = form;
            try { Press(Keys.Enter); }
            finally { MessageBox.ConfirmRemoval = null; }
            waitForIdle(form);
        }

        void ConfirmRemoval(Action<SetupForm> waitForIdle, SetupMessage title)
        {
            var text = Field<SetupText>("text");
            bool working = false;
            Rectangle start = remove.Bounds;
            remove.TextChanged += (sender, args) =>
            {
                if (remove.Text == text[SetupMessage.Working])
                    working = remove.Visible && remove.Bounds == start && primary.Text != remove.Text;
            };
            AcceptRemoval(waitForIdle);
            check(working && !remove.Visible && Field<Label>("stateTitle").Text == text[title],
                "progress appears on Remove, including when Install is hidden");
            check(form.ActiveControl == close && form.AcceptButton == close, "removal defaults to Close");
        }

        void Remove(Action<SetupForm> waitForIdle)
        {
            form.ActiveControl = remove;
            MessageBox.Last = null;
            check(Press(Keys.Enter) && MessageBox.Last == Field<SetupText>("text")[SetupMessage.ConfirmRemove] && remove.Enabled &&
                form.ActiveControl == remove, "declining removal leaves the action focused");
            ConfirmRemoval(waitForIdle, SetupMessage.RemovedTitle);
            form.ActiveControl = languages;
            check(Press(Keys.Enter) && !form.Visible, "Enter from the language list cannot reinstall");
        }

        void RemoveCopy(Installer installer, string elsewhere, Action<SetupForm> waitForIdle)
        {
            Rectangle work = SetWorkArea(860, 700, 250);
            var detail = Field<Label>("stateDetail");
            for (int i = 0; i < SetupText.LanguageNames.Length; i++)
            {
                languages.SelectedIndex = i;
                var text = new SetupText(i);
                string name = SetupText.LanguageNames[i] + " ";
                check(form.Width <= work.Width && form.Height <= work.Height && !form.HorizontalScroll.Visible &&
                    !content.HorizontalScroll.Visible && content.Bottom <= remove.Top &&
                    (remove.Right < close.Left || remove.Bottom < close.Top) &&
                    Fits(remove) && Fits(close) && !primary.Visible && !options.Visible && form.AcceptButton == close &&
                    remove.Text == text[SetupMessage.RemoveCopy] && remove.Text != text[SetupMessage.Remove] &&
                    close.Text == text[SetupMessage.Close], name + "copy removal and Close fit on a narrow screen");
                check(detail.Text == text.Format(SetupMessage.OtherCopyDetail, installer.Folder, elsewhere) &&
                    remove.AccessibleDescription == detail.Text &&
                    detail.Text.Contains(installer.Folder) && detail.Text.Contains(elsewhere), name + "shows both locations");
                form.ActiveControl = remove;
                MessageBox.Last = null;
                check(Press(Keys.Enter) && MessageBox.Last == text.Format(SetupMessage.ConfirmRemoveCopy, installer.Folder) &&
                    MessageBox.Last.Contains(installer.Folder) && MessageBox.Last.Contains("ActiveX") &&
                    remove.Enabled && File.Exists(installer.ManifestPath), name + "declining the scoped prompt keeps the local copy");
            }

            ConfirmRemoval(waitForIdle, SetupMessage.RemovedCopyTitle);
            SetupStatus remaining = installer.GetStatus();
            check(remaining.State == SetupState.OtherLocation && !remaining.HasOwnItems &&
                remaining.RegisteredPath == elsewhere && File.Exists(elsewhere) && !File.Exists(installer.ManifestPath),
                "only the local copy was removed");
            for (int i = 0; i < SetupText.LanguageNames.Length; i++)
            {
                languages.SelectedIndex = i;
                var text = new SetupText(i);
                check(Field<Label>("stateTitle").Text == text[SetupMessage.RemovedCopyTitle] &&
                    detail.Text == text.Format(SetupMessage.RemovedCopyDetail, installer.Folder, elsewhere) &&
                    detail.Text.Contains(installer.Folder) && detail.Text.Contains(elsewhere) &&
                    !remove.Visible && !primary.Visible && !options.Visible && Fits(close) && form.AcceptButton == close,
                    SetupText.LanguageNames[i] + " result identifies both locations and offers only Close");
            }
            form.ActiveControl = languages;
            check(Press(Keys.Enter) && !form.Visible, "Enter dismisses the copy removal result");
        }

        void Interrupted(SetupTarget target, Installer installer, Action<SetupForm> waitForIdle)
        {
            var text = Field<SetupText>("text");
            SetWorkArea(860, 700, 250);
            options.PerformClick();
            check(content.AutoScrollPosition.Y < 0, "short screen scrolls to the options");
            InstallerCheck.InstallWithoutManifest(form, target, installer);
            var title = Field<Label>("stateTitle");
            var detail = Field<Label>("stateDetail");
            check(title.Text == text[SetupMessage.RepairTitle] && primary.Text == text[SetupMessage.Repair] &&
                content.ClientRectangle.Contains(title.Bounds) && (content.ClientRectangle.Contains(detail.Bounds) ||
                    (detail.Bottom - title.Top > content.ClientSize.Height && Press(Keys.PageDown) && detail.Bottom <= content.ClientSize.Height)) &&
                !Field<System.Windows.Forms.Timer>("autoClose").Enabled, "interrupted setup reveals repair instructions");

            // Hold the UI continuation until a local item has reappeared after removal.
            MessageBox.ConfirmRemoval = form;
            try { remove.PerformClick(); }
            finally { MessageBox.ConfirmRemoval = null; }
            using (var mutex = new Mutex(false, target.LockName))
            {
                if (!SpinWait.SpinUntil(() => !Directory.Exists(target.Folder), 15000) || !mutex.WaitOne(15000))
                    throw new TimeoutException("Removal did not finish");
                mutex.ReleaseMutex();
            }
            Directory.CreateDirectory(target.Folder);
            File.WriteAllText(installer.ManifestPath, "{}");
            waitForIdle(form);
            check(title.Text == text[SetupMessage.RepairTitle] && remove.Enabled && form.ActiveControl == close,
                "a local item during verification prevents a false removal result");
        }

        // Called on InstallerCheck's STA with its private hive, dummy payload and parked forms.
        internal static void Run(SetupTarget target, Func<Installer, int, SetupForm> offscreen,
            Action<SetupForm> waitForIdle, Action<bool, string> check)
        {
            var installer = new Installer(target);
            using (target.Root)
            {
                using (var form = offscreen(installer, 1)) new SetupUi(form, check).Install(target, waitForIdle);
                using (var form = offscreen(installer, 1))
                {
                    var ui = new SetupUi(form, check);
                    check(form.ActiveControl == ui.close && form.AcceptButton == ui.close && ui.Press(Keys.Enter) && !form.Visible,
                        "Enter dismisses a healthy installation without reinstalling");
                }
                using (var form = offscreen(installer, 0)) new SetupUi(form, check).CancelUpdate(target, waitForIdle, "1.1.6");
                using (var form = offscreen(installer, 0)) new SetupUi(form, check).CancelUpdate(target, waitForIdle, ReleaseInfo.Version);
                using (var form = offscreen(installer, 0)) new SetupUi(form, check).CancelUpdate(target, waitForIdle, "1.2.0", true);
                using (var form = offscreen(installer, 0))
                {
                    var ui = new SetupUi(form, check);
                    ui.RetryUpdate(target, waitForIdle, true);
                    ui.RetryRemoval(target, waitForIdle);
                    ui.RetryUpdate(target, waitForIdle, false);
                }
                using (var form = offscreen(installer, 0)) new SetupUi(form, check).Reinstall(target, waitForIdle);
                using (var form = offscreen(installer, 0))
                {
                    var ui = new SetupUi(form, check);
                    ui.Installed(target, waitForIdle);
                    ui.Remove(waitForIdle);
                }

                using (var form = offscreen(installer, 1)) new SetupUi(form, check).Interrupted(target, installer, waitForIdle);
                using (var form = offscreen(installer, 1))
                {
                    var ui = new SetupUi(form, check);
                    form.ActiveControl = ui.options;
                    ui.Press(Keys.Enter);
                    ui.TabTo(ui.ieOption);

                    // A registration elsewhere now hides the focused option but allows removing our manifest.
                    Directory.CreateDirectory(target.Folder);
                    File.WriteAllText(installer.ManifestPath, "{}");
                    string elsewhere = Path.Combine(target.WorkRoot, "elsewhere.json");
                    File.WriteAllText(elsewhere, "{}");
                    using (var key = target.Root.CreateSubKey(Installer.HostKey)) key.SetValue("", elsewhere);
                    ui.Refresh();
                    check(!ui.ieOption.Visible && !ui.primary.Visible && ui.remove.Visible &&
                        form.ActiveControl == ui.close && form.AcceptButton == ui.close, "hidden option yields focus to Close");

                    // The dialog mock returns Yes without reactivating setup. The local copy is now the registered one.
                    form.ActiveControl = ui.remove;
                    using (var key = target.Root.OpenSubKey(Installer.HostKey, true)) key.SetValue("", installer.ManifestPath);
                    ui.AcceptRemoval(waitForIdle);
                    check(MessageBox.Last == ui.Field<SetupText>("text").Format(SetupMessage.ConfirmRemoveCopy, installer.Folder) &&
                        ui.Field<SetupStatus>("status").State == SetupState.NeedsRepair && form.ActiveControl == ui.close &&
                        File.Exists(installer.ManifestPath), "copy-only confirmation cannot remove the newly registered copy");
                    using (var key = target.Root.OpenSubKey(Installer.HostKey, true)) key.SetValue("", elsewhere);
                    ui.Refresh();
                    ui.RemoveCopy(installer, elsewhere, waitForIdle);
                }
                using (var form = offscreen(installer, 1))
                {
                    var ui = new SetupUi(form, check);
                    check(!ui.primary.Visible && !ui.remove.Visible && form.ActiveControl == ui.close,
                        "another registration alone starts on Close");
                    check(ui.Press(Keys.Escape) && !form.Visible, "Escape dismisses the blocked setup");
                }
            }
        }
    }
}
