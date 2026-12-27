using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CompatTab
{
    internal sealed class SetupForm : Form
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool SystemParametersInfo(uint action, uint param, out int value, uint flags);
        internal static bool ScreenReaderPresent
        {
            get
            {
                const uint GetScreenReader = 0x0046;
                int enabled;
                return SystemParametersInfo(GetScreenReader, 0, out enabled, 0) && enabled != 0;
            }
        }

        static readonly bool Contrast = SystemInformation.HighContrast;
        static readonly Color Page = Contrast ? SystemColors.Window : Color.White;
        static readonly Color Bar = Contrast ? SystemColors.Window : Color.FromArgb(247, 249, 252);
        static readonly Color Ink = Contrast ? SystemColors.WindowText : Color.FromArgb(22, 35, 55);
        static readonly Color Muted = Contrast ? SystemColors.WindowText : Color.FromArgb(83, 98, 120);
        static readonly Color Line = Contrast ? SystemColors.WindowText : Color.FromArgb(215, 223, 234);
        static readonly Color Edge = Contrast ? SystemColors.WindowText : Color.FromArgb(134, 145, 163);
        static readonly Color Primary = Contrast ? SystemColors.Highlight : Color.FromArgb(35, 85, 204);
        static readonly Color PrimaryText = Contrast ? SystemColors.HighlightText : Color.White;
        static readonly Color Off = Contrast ? SystemColors.Control : Color.FromArgb(238, 240, 244);
        static readonly Color Good = Contrast ? SystemColors.WindowText : Color.FromArgb(25, 118, 83);
        static readonly Color Warning = Contrast ? SystemColors.WindowText : Color.FromArgb(198, 106, 0);

        enum LastAction { None, Installed, Removed }
        enum Mark { Ready, Done, Attention }

        readonly Installer installer;
        readonly bool askToRemove;
        readonly float scale;
        readonly Panel content, header, headerLine, line, barLine;
        readonly PictureBox logo, stateMark;
        readonly Label title, subtitle, stateTitle, stateDetail, ieHint, footer;
        readonly ComboBox languages;
        readonly CheckBox ieOption;
        readonly Button primary, remove, close, options;
        readonly Timer autoClose = new Timer { Interval = 2200 };
        Font body, bold, large;
        SetupText text;
        SetupStatus status;
        Mark mark;
        LastAction lastAction;
        SetupResult lastResult;
        bool busy, expanded;
        bool? ieChoice;

        internal SetupForm(Installer installer, int language, bool askToRemove)
        {
            this.installer = installer;
            this.askToRemove = askToRemove;
            using (Graphics graphics = CreateGraphics()) scale = graphics.DpiX / 96f;

            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            BackColor = Page;
            ForeColor = Ink;
            ClientSize = new Size(S(580), S(400));
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            content = new Panel { AutoScroll = true, TabIndex = 2 };
            header = new Panel { BackColor = Page, TabIndex = 0 };
            headerLine = new Panel { BackColor = Line };
            logo = new PictureBox { SizeMode = PictureBoxSizeMode.StretchImage, BackColor = Page, AccessibleRole = AccessibleRole.Graphic };
            title = MakeLabel(Ink, Page);
            title.Text = "CompatTab";
            subtitle = MakeLabel(Muted, Page);
            languages = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            languages.Items.AddRange(SetupText.LanguageNames);
            header.Controls.AddRange(new Control[] { logo, title, subtitle, languages });

            stateMark = new PictureBox { BackColor = Page };
            stateMark.Paint += (sender, args) => DrawMark(args.Graphics);
            stateTitle = MakeLabel(Ink, Page);
            stateDetail = MakeLabel(Muted, Page);

            options = MakeButton(1);
            options.FlatAppearance.BorderSize = 0;
            options.ForeColor = Contrast ? SystemColors.WindowText : Primary;
            options.Click += (sender, args) =>
            {
                expanded = !expanded;
                ShowStatus();
                // Scroll just far enough to reveal the options, keeping the toggle in view.
                if (expanded && content.VerticalScroll.Visible)
                    content.AutoScrollPosition = new Point(0, options.Top - content.AutoScrollPosition.Y - S(8));
            };
            ieOption = new CheckBox { TabIndex = 2, UseMnemonic = false };
            ieOption.Paint += (sender, args) => { if (Contrast && !ieOption.Enabled) DrawDisabledOption(args.Graphics); };
            ieHint = MakeLabel(Muted, Page);
            primary = MakeButton(0);
            primary.Click += (sender, args) => Run(true);
            remove = MakeButton(3);
            remove.Click += (sender, args) => ConfirmAndRemove();
            close = MakeButton(1);
            close.Click += (sender, args) => Close();
            line = new Panel { BackColor = Line };
            footer = MakeLabel(Muted, Page);
            barLine = new Panel { BackColor = Line };
            content.Controls.AddRange(new Control[]
            {
                header, headerLine, stateMark, stateTitle, stateDetail, options, line, ieOption, ieHint, footer
            });
            foreach (Control field in new Control[] { languages, options, ieOption })
                field.Enter += (sender, args) => content.ScrollControlIntoView((Control)sender);
            Controls.AddRange(new Control[] { primary, close, content, remove, barLine });
            autoClose.Tick += (sender, args) =>
            {
                autoClose.Stop();
                RefreshStatus();
                if (lastAction == LastAction.Installed) Close();
            };
            CancelButton = close;
            ShowApplicationIcon();

            status = ReadStatus();
            ieOption.Checked = status.DefaultIe11;
            ieOption.CheckedChanged += (sender, args) => ieChoice = ieOption.Checked;
            languages.SelectedIndex = language;
            languages.SelectedIndexChanged += (sender, args) => ChangeLanguage(languages.SelectedIndex);
            ChangeLanguage(language);
            ResumeLayout(false);

            Activated += (sender, args) => RefreshStatus();
        }

        int S(int value) { return (int)Math.Round(value * scale); }

        static Label MakeLabel(Color color, Color background)
        {
            return new Label { ForeColor = color, BackColor = background, UseMnemonic = false };
        }

        static Button MakeButton(int tabIndex)
        {
            return new SetupButton { FlatStyle = FlatStyle.Flat, TabIndex = tabIndex, UseMnemonic = false };
        }

        void ShowApplicationIcon()
        {
            try
            {
                using (Icon icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location))
                {
                    Icon = (Icon)icon.Clone();
                    logo.Image = icon.ToBitmap();
                }
            }
            catch (ArgumentException) { }       // A network path has no associated icon.
            catch (IOException) { }
            // The associated icon has one size. The resource also has a sharp one for the title bar.
            using (Stream file = Assembly.GetExecutingAssembly().GetManifestResourceStream("CompatTab.ico"))
                if (file != null) Icon = new Icon(file);
        }

        void ChangeLanguage(int language)
        {
            text = new SetupText(language);
            using (Font system = SystemFonts.MessageBoxFont) SetTextSize(system.SizeInPoints);
        }

        void SetTextSize(float points)
        {
            points = Math.Max(9f, points);
            Font oldBody = body, oldBold = bold, oldLarge = large;
            body = new Font(text.FontName, points);
            bold = new Font(text.FontName, points + 3f, FontStyle.Bold);
            large = new Font(text.FontName, points + 6f, FontStyle.Bold);
            Font = body;
            title.Font = large;
            stateTitle.Font = bold;
            foreach (Font font in new[] { oldBody, oldBold, oldLarge }) if (font != null) font.Dispose();
            ShowStatus();
        }

        SetupStatus ReadStatus()
        {
            try { return installer.GetStatus(); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            catch (ObjectDisposedException) { }
            return new SetupStatus { State = SetupState.Unavailable };
        }

        void FollowDefault()
        {
            ieOption.Checked = status.DefaultIe11;
            ieChoice = null;
        }

        static bool SameInstallation(SetupStatus a, SetupStatus b)
        {
            return a.State == b.State && a.InstalledVersion == b.InstalledVersion && a.HasOwnItems == b.HasOwnItems &&
                string.Equals(a.RegisteredPath, b.RegisteredPath, StringComparison.OrdinalIgnoreCase);
        }

        bool CanRepeat(Button action, SetupStatus requested)
        {
            return action.Enabled && SameInstallation(requested, status) && requested.HasIeMode == status.HasIeMode;
        }

        void RefreshStatus()
        {
            if (busy) return;
            SetupStatus current = ReadStatus();
            if (!SameInstallation(current, status))
            {
                autoClose.Stop();
                lastAction = LastAction.None;
                ieChoice = null;
                // Enter must not act on a different installation, even if the button still has the same label.
                if (ActiveControl == primary || ActiveControl == remove) ActiveControl = close;
            }
            status = current;
            if (!ieChoice.HasValue) FollowDefault();
            ShowStatus();
        }

        void ShowStatus()
        {
            if (busy) return;
            SuspendLayout();
            Text = text[SetupMessage.WindowTitle];
            subtitle.Text = text[SetupMessage.Subtitle];
            languages.AccessibleName = text[SetupMessage.Language];
            options.Text = (expanded ? "−  " : "+  ") + text[SetupMessage.Options];
            ieOption.Text = text[SetupMessage.IeOption];
            ieHint.Text = text[SetupMessage.IeHint];
            ieOption.AccessibleDescription = ieHint.Text;
            footer.Text = text[SetupMessage.Footer] + "\n" + installer.Folder;
            bool other = status.State == SetupState.OtherLocation;
            remove.Text = text[other && status.HasOwnItems ? SetupMessage.RemoveCopy : SetupMessage.Remove];
            close.Text = text[SetupMessage.Close];

            string installed = status.InstalledVersion == null ? "" : status.InstalledVersion.ToString(3);
            SetupMessage action = SetupMessage.Install;
            mark = Mark.Ready;
            switch (status.State)
            {
                case SetupState.Unavailable:
                    ShowState(text[SetupMessage.CheckFailed], text[SetupMessage.CheckAgain]);
                    mark = Mark.Attention;
                    break;
                case SetupState.Installed:
                    ShowState(text.Format(SetupMessage.InstalledTitle, installed), text[SetupMessage.InstalledDetail]);
                    action = SetupMessage.Reinstall;
                    mark = Mark.Done;
                    break;
                case SetupState.OlderInstalled:
                    ShowState(text.Format(SetupMessage.OlderTitle, installed, ReleaseInfo.Version), text[SetupMessage.OlderDetail]);
                    action = SetupMessage.Update;
                    break;
                case SetupState.NewerInstalled:
                    ShowState(text.Format(SetupMessage.NewerTitle, installed), text.Format(SetupMessage.NewerDetail, ReleaseInfo.Version));
                    mark = Mark.Attention;
                    break;
                case SetupState.NeedsRepair:
                    ShowState(text[SetupMessage.RepairTitle], text[SetupMessage.RepairDetail]);
                    action = SetupMessage.Repair;
                    mark = Mark.Attention;
                    break;
                case SetupState.OtherLocation:
                    ShowState(text[SetupMessage.OtherTitle], status.HasOwnItems
                        ? text.Format(SetupMessage.OtherCopyDetail, installer.Folder, status.RegisteredPath)
                        : text.Format(SetupMessage.OtherDetail, status.RegisteredPath));
                    mark = Mark.Attention;
                    break;
                default:
                    ShowState(text.Format(SetupMessage.ReadyTitle, ReleaseInfo.Version), text[SetupMessage.ReadyDetail]);
                    break;
            }
            bool done = lastAction == LastAction.Installed && status.State == SetupState.Installed;
            if (done || lastAction == LastAction.Removed)
            {
                if (done) ShowState(text[SetupMessage.DoneTitle], text[SetupMessage.DoneDetail]);
                else if (other) ShowState(text[SetupMessage.RemovedCopyTitle],
                    text.Format(SetupMessage.RemovedCopyDetail, installer.Folder, status.RegisteredPath));
                else ShowState(text[SetupMessage.RemovedTitle], text[SetupMessage.RemovedDetail]);
                string notes = text.Notes(lastResult);
                if (notes.Length > 0) stateDetail.Text += "\n" + notes;
                mark = Mark.Done;
            }
            stateMark.Invalidate();

            bool editable = !done && status.State != SetupState.NewerInstalled && status.State != SetupState.Unavailable;
            bool canInstall = editable && !other;
            bool canRemove = editable && status.State != SetupState.NotInstalled && (!other || status.HasOwnItems);
            // Reinstall is an explicit maintenance action. Enter also dismisses results and uninstall UI.
            AcceptButton = canInstall && status.State != SetupState.Installed &&
                lastAction == LastAction.None && !askToRemove ? primary : close;
            if ((!canInstall && (ActiveControl == primary || ActiveControl == options || ActiveControl == ieOption)) ||
                (!canRemove && ActiveControl == remove)) ActiveControl = close;
            primary.Text = text[action];
            primary.Visible = canInstall;
            SetEnabled(primary, canInstall);
            remove.Visible = canRemove;
            SetEnabled(remove, canRemove);
            SetEnabled(close, true);
            string description = stateTitle.Text + " " + stateDetail.Text;
            primary.AccessibleDescription = canInstall ? description : null;
            remove.AccessibleDescription = other && canRemove ? stateDetail.Text : null;
            close.AccessibleDescription = AcceptButton == close ? description : null;
            options.Visible = options.Enabled = canInstall;
            line.Visible = ieOption.Visible = ieHint.Visible = footer.Visible = canInstall && expanded;
            ieOption.Enabled = canInstall;
            languages.Enabled = true;
            Arrange(canInstall, canRemove);
            ResumeLayout(true);
        }

        void ShowState(string heading, string detail)
        {
            stateTitle.Text = heading;
            stateDetail.Text = detail;
        }

        void SetEnabled(Button button, bool enabled)
        {
            bool main = button == AcceptButton;
            button.Enabled = enabled;
            button.BackColor = !enabled ? Off : main ? Primary : Page;
            button.ForeColor = main ? PrimaryText : Ink;
            button.FlatAppearance.BorderColor = !enabled ? Line : main ? Primary : Edge;
            if (Contrast) return;       // Windows picks the hover colors that suit the theme.
            button.FlatAppearance.MouseOverBackColor = main ? Color.FromArgb(25, 65, 162) : Color.FromArgb(240, 243, 248);
            button.FlatAppearance.MouseDownBackColor = main ? Color.FromArgb(19, 51, 130) : Color.FromArgb(224, 235, 255);
        }

        // An arrow for a pending install or update, a check for a finished one, a warning sign for anything else.
        // The heading beside it says the same in words.
        void DrawMark(Graphics graphics)
        {
            Color color = mark == Mark.Done ? Good : mark == Mark.Attention ? Warning : Contrast ? Ink : Primary;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.ScaleTransform(stateMark.Width / 14f, stateMark.Height / 14f);
            using (var pen = new Pen(color, 2f))
            {
                if (mark == Mark.Done) graphics.DrawLines(pen, new[] { new PointF(1, 7), new PointF(5, 11), new PointF(13, 3) });
                else if (mark == Mark.Ready)
                {
                    graphics.DrawLine(pen, 7, 1, 7, 9);
                    graphics.DrawLines(pen, new[] { new PointF(3, 5), new PointF(7, 9), new PointF(11, 5) });
                    graphics.DrawLine(pen, 1, 13, 13, 13);
                }
                else using (var brush = new SolidBrush(color)) using (var cutout = new Pen(Page, 2f))
                {
                    graphics.FillPolygon(brush, new[] { new PointF(7, 0), new PointF(14, 13), new PointF(0, 13) });
                    graphics.DrawLine(cutout, 7, 4, 7, 8.5f);
                    graphics.DrawLine(cutout, 7, 9.5f, 7, 11.5f);
                }
            }
        }

        // Windows Forms draws a disabled check box label black on black in a dark contrast theme.
        // This replaces the label with one in the disabled text color of the theme.
        void DrawDisabledOption(Graphics graphics)
        {
            Rectangle area = ieOption.ClientRectangle;
            area.X = S(17);
            area.Width -= area.X;
            using (var brush = new SolidBrush(ieOption.BackColor)) graphics.FillRectangle(brush, area);
            TextRenderer.DrawText(graphics, ieOption.Text, ieOption.Font, area, SystemColors.GrayText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
        }

        // Keep the actions in view on short screens. Reflow the text before resorting to scrolling.
        void Arrange(bool canInstall, bool canRemove)
        {
            if (AutoScroll) AutoScrollPosition = Point.Empty;
            Rectangle work = Screen.FromControl(this).WorkingArea;
            Size frame = SizeFromClientSize(Size.Empty);
            bool compact = work.Width - frame.Width < S(380);
            int margin = S(compact ? 12 : 24), gap = S(8), hairline = Math.Max(1, S(1));
            int working = ButtonWidth(text[SetupMessage.Working], 0);
            int mainWidth = canInstall ? Math.Max(working, ButtonWidth(primary.Text, compact ? 100 : 124)) : 0;
            int removeWidth = canRemove ? Math.Max(working, ButtonWidth(remove.Text, compact ? 76 : 92)) : 0;
            int closeWidth = ButtonWidth(close.Text, compact ? 76 : 92);
            // Keep Close on the right. Move actions up a row before scrolling the whole window.
            int minWidth = 2 * margin + Math.Max(S(200), Math.Max(mainWidth, closeWidth));
            int pageWidth = Math.Max(minWidth, Math.Min(S(580), work.Width - frame.Width));
            removeWidth = Math.Min(removeWidth, pageWidth - 2 * margin);
            int closeLeft = pageWidth - margin - closeWidth;
            bool stackMain = canInstall && closeLeft - gap - mainWidth < margin;
            int mainLeft = (stackMain ? pageWidth - margin : closeLeft - gap) - mainWidth;
            bool stackRemove = canRemove && margin + removeWidth + gap > (canInstall ? mainLeft : closeLeft);
            int height = Math.Max(S(32), body.Height + S(12)), padding = S(14);
            int removeHeight = stackRemove ? Math.Max(height, WrappedHeight(remove, removeWidth - S(16)) + S(10)) : height;
            int available = work.Height - frame.Height - hairline - 2 * padding - height;
            if (stackMain) available -= height + gap;
            if (stackRemove) available -= removeHeight + gap;
            if (pageWidth + frame.Width > work.Width) available -= SystemInformation.HorizontalScrollBarHeight;
            available = Math.Max(S(64), available);

            content.SuspendLayout();
            Point scroll = content.AutoScrollPosition;
            content.AutoScrollPosition = Point.Empty;
            int needed = ArrangeContent(pageWidth, margin, canInstall);
            if (needed > available)
                needed = ArrangeContent(pageWidth - SystemInformation.VerticalScrollBarWidth, margin, canInstall);
            // Keep Close in place while the completion message replaces the options.
            int extra = Math.Min(close.Top - padding - hairline, available) - needed;
            if (lastAction == LastAction.Installed && extra > 0)
            {
                stateTitle.Top += extra / 2;
                stateMark.Top += extra / 2;
                stateDetail.Top += extra / 2;
                needed += extra;
            }
            content.SetBounds(0, 0, pageWidth, Math.Min(needed, available));
            content.AutoScrollMinSize = new Size(0, needed);
            content.ResumeLayout(true);
            if (ActiveControl == languages) content.ScrollControlIntoView(languages);
            else if (scroll.Y < 0 && lastAction == LastAction.None)
                content.AutoScrollPosition = new Point(0, -scroll.Y);
            else if (stateDetail.Bottom > content.ClientSize.Height)
                content.AutoScrollPosition = new Point(0, stateTitle.Top - gap);

            barLine.SetBounds(0, content.Bottom, pageWidth, hairline);
            int y = barLine.Bottom + padding;
            remove.SetBounds(margin, y, removeWidth, removeHeight);
            if (stackRemove) y += removeHeight + gap;
            primary.SetBounds(mainLeft, y, mainWidth, height);
            if (stackMain) y += height + gap;
            close.SetBounds(closeLeft, y, closeWidth, height);
            FitPage(work, new Size(pageWidth, close.Bottom + padding));
            Invalidate();
        }

        // Marks and the check box start at the margin. Text shares one column beside them.
        int ArrangeContent(int pageWidth, int margin, bool canInstall)
        {
            int right = pageWidth - margin, hairline = Math.Max(1, S(1));

            // Windows supplies the icon at 32 px per 96 DPI. The same size here keeps it sharp.
            int left = margin + S(32) + S(14);
            int headerWidth = right - left - S(8);
            int languageWidth = S(88);
            foreach (string name in SetupText.LanguageNames)
                languageWidth = Math.Max(languageWidth, TextRenderer.MeasureText(name, body).Width + SystemInformation.VerticalScrollBarWidth + S(8));
            bool below = headerWidth < title.PreferredWidth + languageWidth;
            if (!below) languageWidth = Math.Max(languageWidth, Math.Min(S(126), headerWidth - title.PreferredWidth - S(20)));
            headerWidth = below ? right - left : headerWidth - languageWidth;
            int titleBottom = PlaceText(title, left, S(14), headerWidth);
            int subtitleBottom = PlaceText(subtitle, left, titleBottom + S(2), headerWidth);
            int headerHeight = Math.Max(S(80), subtitleBottom + S(14));
            if (below) headerHeight += languages.Height + S(8);
            header.SetBounds(0, 0, pageWidth, headerHeight);
            headerLine.SetBounds(0, header.Bottom, pageWidth, hairline);
            logo.SetBounds(margin, below ? S(14) : (header.Height - S(32)) / 2, S(32), S(32));
            languages.SetBounds(below ? left : right - languageWidth, below ? subtitleBottom + S(8) :
                (header.Height - languages.Height) / 2, languageWidth, languages.Height);

            int column = margin + S(20), width = right - column;
            int y = PlaceText(stateTitle, column, headerLine.Bottom + S(20), width) + S(4);
            stateMark.SetBounds(margin, stateTitle.Top + (stateTitle.Font.Height - S(14)) / 2, S(14), S(14));
            y = PlaceText(stateDetail, column, y, width) + S(12);
            if (canInstall)
            {
                int optionWidth = Math.Min(width + S(8), TextRenderer.MeasureText(options.Text, body).Width + S(16));
                int optionHeight = WrappedHeight(options, optionWidth - S(16)) + S(10);
                options.SetBounds(column - S(8), y, optionWidth, Math.Max(S(28), optionHeight));
                y = options.Bottom + S(10);
                if (expanded)
                {
                    line.SetBounds(margin, y, right - margin, hairline);
                    int checkHeight = WrappedHeight(ieOption, width) + S(6);
                    ieOption.SetBounds(margin, line.Bottom + S(14), right - margin, Math.Max(S(24), checkHeight));
                    y = PlaceText(ieHint, column, ieOption.Bottom + S(1), width) + S(14);
                    y = PlaceText(footer, column, y, width) + S(20);
                }
            }
            else y += S(12);

            return y;
        }

        // On very small desktops even the button row may not fit.
        void FitPage(Rectangle work, Size page)
        {
            Size frame = SizeFromClientSize(page);
            bool scroll = frame.Width > work.Width || frame.Height > work.Height;
            AutoScrollMinSize = scroll ? page : Size.Empty;
            AutoScroll = scroll;
            if (frame.Height > work.Height) frame.Width += SystemInformation.VerticalScrollBarWidth;
            if (frame.Width > work.Width) frame.Height += SystemInformation.HorizontalScrollBarHeight;
            Size = new Size(Math.Min(frame.Width, work.Width), Math.Min(frame.Height, work.Height));
            if (Visible && TopLevel)
                Location = new Point(Math.Max(work.Left, Math.Min(Left, work.Right - Width)),
                    Math.Max(work.Top, Math.Min(Top, work.Bottom - Height)));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (content.VerticalScroll.Visible && ActiveControl != languages && (keyData == Keys.PageUp || keyData == Keys.PageDown))
            {
                int step = content.ClientSize.Height - body.Height;
                int y = -content.AutoScrollPosition.Y + (keyData == Keys.PageUp ? -step : step);
                content.AutoScrollPosition = new Point(0, Math.Max(0, y));
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        static int PlaceText(Label label, int x, int y, int width)
        {
            x -= TextInset(label);
            int height = label.GetPreferredSize(new Size(width, 0)).Height;
            label.SetBounds(x, y, width, height);
            return y + height;
        }

        // A label draws its text a sixth of the font height inside its left edge. Placing the label
        // that much further left lines up text of every size.
        static int TextInset(Label label) { return (int)Math.Ceiling(label.Font.Height / 6f); }

        int ButtonWidth(string caption, int minimum)
        {
            return Math.Max(S(minimum), TextRenderer.MeasureText(caption, body).Width + S(24));
        }

        // ButtonBase.GetPreferredSize can report one line even when the caption wraps.
        int WrappedHeight(ButtonBase button, int width)
        {
            return TextRenderer.MeasureText(button.Text, body, new Size(width, 0),
                TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak).Height;
        }

        async void Run(bool installing)
        {
            if (busy || lastAction == LastAction.Installed || status.State == SetupState.Unavailable) return;
            SetupStatus requested = status;
            // A temporarily unreadable version can reset the check box while Retry is open.
            // Reuse the original choice only after the installation matches again.
            bool? useIe11 = ieChoice;
            Button action = installing ? primary : remove;
            while (true)
            {
                SetupException failure = null;
                SetBusy(action);
                try
                {
                    SetupResult result = await Task.Run(() => installing ? installer.Install(useIe11) : installer.Uninstall());
                    lastResult = result;
                    lastAction = installing ? LastAction.Installed : LastAction.Removed;
                }
                catch (SetupException error)
                {
                    failure = error;
                    lastAction = LastAction.None;
                }
                finally
                {
                    try
                    {
                        status = ReadStatus();
                        // Removing our own files can legitimately leave a registration in another folder.
                        bool removed = status.State == SetupState.NotInstalled ||
                            (status.State == SetupState.OtherLocation && !status.HasOwnItems);
                        if ((lastAction == LastAction.Removed && !removed) ||
                            (lastAction == LastAction.Installed && status.State != SetupState.Installed))
                            lastAction = LastAction.None;
                        if (lastAction == LastAction.Removed) expanded = false;
                        if (failure == null || !ieChoice.HasValue || !SameInstallation(requested, status)) FollowDefault();
                    }
                    finally { SetBusy(null); }
                }
                ActiveControl = failure != null && CanRepeat(action, requested) ? action : close;
                if (failure == null)
                {
                    if (lastAction == LastAction.None) content.ScrollControlIntoView(stateTitle);
                    if (lastAction == LastAction.Installed && text.Notes(lastResult).Length == 0 && !ScreenReaderPresent)
                        autoClose.Start();
                    return;
                }
                // Another setup may finish while the dialog is open, even without an Activated event.
                DialogResult response = ShowFailure(failure);
                RefreshStatus();
                if (!CanRepeat(action, requested))
                {
                    FollowDefault();
                    ActiveControl = close;
                    content.ScrollControlIntoView(stateTitle);
                    return;
                }
                if (useIe11.HasValue)
                {
                    ieOption.Checked = useIe11.Value;
                    ieChoice = useIe11;
                }
                if (response != DialogResult.Retry) return;
            }
        }

        DialogResult ShowFailure(SetupException failure)
        {
            bool canRetry = failure.Code == SetupCode.AppRunning || failure.Code == SetupCode.SetupBusy;
            return MessageBox.Show(this, text.Describe(failure), Text,
                canRetry ? MessageBoxButtons.RetryCancel : MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void SetBusy(Button action)
        {
            busy = action != null;
            UseWaitCursor = busy;
            if (!busy) { ShowStatus(); return; }

            // Keep the layout still and show progress on the action the user chose.
            AcceptButton = null;
            ActiveControl = null;
            action.Text = text[SetupMessage.Working];
            SetEnabled(primary, false);
            SetEnabled(remove, false);
            SetEnabled(close, false);
            languages.Enabled = options.Enabled = ieOption.Enabled = false;
        }

        void ConfirmAndRemove()
        {
            if (!remove.Enabled) return;
            SetupStatus requested = status;
            string question = requested.State == SetupState.OtherLocation
                ? text.Format(SetupMessage.ConfirmRemoveCopy, installer.Folder)
                : text[SetupMessage.ConfirmRemove];
            if (MessageBox.Show(this, question, Text, MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            // Another setup can change which copy this means without an Activated event.
            RefreshStatus();
            if (remove.Enabled && SameInstallation(requested, status)) Run(false);
        }

        protected override void OnShown(EventArgs args)
        {
            base.OnShown(args);
            ActiveControl = (Button)AcceptButton;
            if (askToRemove) BeginInvoke(new Action(ConfirmAndRemove));
        }

        // Only the content above the button bar scrolls.
        protected override void OnPaint(PaintEventArgs args)
        {
            base.OnPaint(args);
            using (var brush = new SolidBrush(Bar))
                args.Graphics.FillRectangle(brush, 0, barLine.Bottom, ClientSize.Width, ClientSize.Height - barLine.Bottom);
        }

        protected override void OnFormClosing(FormClosingEventArgs args)
        {
            // Let a running change finish or roll back before the process ends.
            if (busy && args.CloseReason == CloseReason.UserClosing) args.Cancel = true;
            base.OnFormClosing(args);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing) return;
            autoClose.Dispose();
            if (logo.Image != null) logo.Image.Dispose();
            foreach (Font font in new[] { body, bold, large }) if (font != null) font.Dispose();
        }

        // Redraws the keyboard focus outline in the text color. The standard flat outline is hard to see on blue.
        sealed class SetupButton : Button
        {
            protected override void OnPaint(PaintEventArgs args)
            {
                base.OnPaint(args);
                if (!Focused || !ShowFocusCues) return;
                Rectangle area = ClientRectangle;
                area.Inflate(-5, -5);       // The same line as the standard outline.
                ControlPaint.DrawBorder(args.Graphics, area, ForeColor, ButtonBorderStyle.Solid);
            }
        }
    }
}
