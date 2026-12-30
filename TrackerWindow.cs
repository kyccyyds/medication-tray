using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows.Forms;

namespace MedicationTray
{
    internal sealed class TrackerWindow : Form
    {
        private const int CountLimit = 99999;
        private static readonly Color Paper = Color.FromArgb(249, 251, 250);
        private static readonly Color Ink = Color.FromArgb(29, 43, 39);
        private static readonly Color Muted = Color.FromArgb(82, 102, 94);
        private static readonly Color Line = Color.FromArgb(220, 229, 224);
        private static readonly Color Soft = Color.FromArgb(233, 240, 236);
        private static readonly Color Green = Color.FromArgb(36, 102, 83);
        private static readonly Color DarkGreen = Color.FromArgb(30, 86, 70);
        private static readonly Color Completed = Color.FromArgb(220, 235, 227);
        private static readonly Color CompletedText = Color.FromArgb(55, 92, 75);
        private static readonly Color Red = Color.FromArgb(157, 53, 47);
        private static readonly string[] PeriodNames = { "早", "中", "晚", "随时" };

        private enum Page { Today, Settings, Add, ConfirmRemove, Welcome, TrayHelp }
        private enum ButtonStyle { Quiet, Primary, Complete, Border, Selected, Remove }

        private readonly Tracker tracker;
        private readonly StartupPreferences startup;
        private readonly Timer clock = new Timer();
        private readonly Font bodyFont = new Font("Microsoft YaHei UI", 9f);
        private readonly Font smallFont = new Font("Microsoft YaHei UI", 8.5f);
        private readonly Font nameFont = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
        private readonly Font titleFont = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
        private readonly Font symbolFont = new Font("Segoe UI Symbol", 14f);
        private readonly PictureBox mark = new PictureBox();
        private readonly Label title;
        private readonly Label headerRule;
        private readonly ActionButton settings;
        private readonly ActionButton back;
        private readonly Panel today = new Panel();
        private readonly Panel list = new Panel { AutoScroll = true };
        private readonly Panel footer = new Panel();
        private readonly Label footerRule;
        private readonly Label receipt;
        private readonly ActionButton undo;
        private readonly Label empty;
        private readonly ActionButton emptyAdd;
        private readonly List<MedicineRow> rows = new List<MedicineRow>();

        private readonly Panel editor = new Panel { AutoScroll = true };
        private readonly ComboBox picker = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox medicineName = new TextBox { MaxLength = 48 };
        private readonly NumericUpDown target = CountField(1);
        private readonly NumericUpDown current = CountField(0);
        private readonly TextBox amount = new TextBox { MaxLength = 20 };
        private readonly ComboBox unit = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ActionButton[] periods = new ActionButton[PeriodNames.Length];
        private readonly Label pickerLabel;
        private readonly Label nameLabel;
        private readonly Label targetLabel;
        private readonly Label countLabel;
        private readonly Label amountLabel;
        private readonly Label unitLabel;
        private readonly Label periodLabel;
        private readonly Label editorError;
        private readonly ActionButton add;
        private readonly ActionButton remove;
        private readonly ActionButton cancel;
        private readonly ActionButton save;
        private readonly Panel confirmation = new Panel();
        private readonly Label confirmText;
        private readonly ActionButton cancelRemove;
        private readonly ActionButton confirmRemove;
        private readonly CheckBox startupCheck = new CheckBox { Text = "开机自启", UseMnemonic = false };
        private readonly ActionButton trayHelp;
        private readonly Label startupRule;
        private readonly Label startupError;
        private readonly Label noMedicineSettings;
        private readonly Panel onboarding = new Panel { AutoScroll = true };
        private readonly Label welcomeQuestion;
        private readonly Label welcomeCaption;
        private readonly Label welcomeRule;
        private readonly Label trayTipTitle;
        private readonly Label trayTip;
        private readonly Label welcomeError;
        private readonly ActionButton welcomeLater;
        private readonly ActionButton welcomeEnable;
        private readonly HashSet<string> selectedPeriods = new HashSet<string>();
        private Rectangle anchor;
        private int dpi = 96;
        private Page page;
        private Page addReturnPage;
        private bool fillingPicker;
        private bool syncingStartup;
        private bool startupChecked;
        private string countForDay;
        private string lastRefreshError;

        public TrackerWindow(Tracker tracker, StartupPreferences startup)
        {
            this.tracker = tracker;
            this.startup = startup;
            Text = "吃药记录";
            AccessibleName = Text;
            AutoScaleMode = AutoScaleMode.None;
            Font = bodyFont;
            BackColor = Paper;
            ForeColor = Ink;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            DoubleBuffered = true;

            title = NewLabel(Text, titleFont, Ink);
            headerRule = new Label { BackColor = Line };
            settings = NewButton("⚙", ButtonStyle.Quiet, delegate { OpenSettings(); });
            settings.AccessibleName = "设置";
            settings.Font = symbolFont;
            back = NewButton("‹", ButtonStyle.Quiet, delegate { GoBack(); });
            back.AccessibleName = "返回";
            back.Font = symbolFont;
            using (Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            {
                if (icon != null) mark.Image = icon.ToBitmap();
            }
            mark.SizeMode = PictureBoxSizeMode.Zoom;

            footerRule = new Label { BackColor = Line };
            receipt = NewLabel("", smallFont, Muted);
            receipt.AutoEllipsis = true;
            undo = NewButton("撤销上次记录", ButtonStyle.Quiet, delegate { Undo(); });
            undo.Enabled = false;
            empty = NewLabel("暂无药品", bodyFont, Muted);
            empty.TextAlign = ContentAlignment.MiddleCenter;
            emptyAdd = NewButton("新增药品", ButtonStyle.Primary, delegate { OpenAdd(); });
            footer.Controls.AddRange(new Control[] { footerRule, receipt, undo });
            today.Controls.AddRange(new Control[] { list, footer, empty, emptyAdd });

            pickerLabel = NewLabel("选择药品", smallFont, Muted);
            nameLabel = NewLabel("药名", smallFont, Muted);
            targetLabel = NewLabel("每天次数", smallFont, Muted);
            countLabel = NewLabel("今天已吃次数", smallFont, Muted);
            amountLabel = NewLabel("每次用量（可留空）", smallFont, Muted);
            unitLabel = NewLabel("单位", smallFont, Muted);
            periodLabel = NewLabel("服用时段", smallFont, Muted);
            editorError = NewLabel("", smallFont, Red);
            editorError.AutoEllipsis = true;
            add = NewButton("＋ 新增药品", ButtonStyle.Border, delegate { OpenAdd(); });
            remove = NewButton("移除药品", ButtonStyle.Remove, delegate { RequestRemove(); });
            cancel = NewButton("取消", ButtonStyle.Quiet, delegate { GoBack(); });
            save = NewButton("保存", ButtonStyle.Primary, delegate { Save(); });
            picker.AccessibleName = "选择药品";
            medicineName.AccessibleName = "药名";
            target.AccessibleName = "每天次数";
            current.AccessibleName = "今天已吃次数";
            amount.AccessibleName = "每次用量（可留空）";
            unit.AccessibleName = "单位";
            unit.Items.AddRange(new object[] { "请选择", "片", "粒" });
            picker.DisplayMember = "Name";
            picker.SelectedIndexChanged += delegate
            {
                if (!fillingPicker && page == Page.Settings)
                {
                    RefreshFromTracker();
                    LoadFields(SelectedMedicine);
                }
            };
            editor.Controls.AddRange(new Control[]
            {
                pickerLabel, picker, add, nameLabel, medicineName, targetLabel, target,
                countLabel, current, amountLabel, amount, unitLabel, unit, periodLabel
            });
            for (int index = 0; index < periods.Length; index++)
            {
                string period = PeriodNames[index];
                periods[index] = NewButton(period, ButtonStyle.Border, delegate { TogglePeriod(period); });
                editor.Controls.Add(periods[index]);
            }
            editor.Controls.AddRange(new Control[] { editorError, remove, cancel, save });

            startupCheck.CheckedChanged += delegate
            {
                if (!syncingStartup) ChangeStartup(startupCheck.Checked, false);
            };
            trayHelp = NewButton("怎么拖图标？", ButtonStyle.Border, delegate { ApplyPage(Page.TrayHelp); });
            startupRule = new Label { BackColor = Line };
            startupError = NewLabel("", smallFont, Red);
            noMedicineSettings = NewLabel("暂无药品", smallFont, Muted);
            editor.Controls.AddRange(new Control[]
            {
                startupCheck, trayHelp, startupRule, startupError, noMedicineSettings
            });

            confirmText = NewLabel("", nameFont, Ink);
            cancelRemove = NewButton("取消", ButtonStyle.Quiet, delegate { GoBack(); });
            confirmRemove = NewButton("确认移除", ButtonStyle.Remove, delegate { Remove(); });
            confirmation.Controls.AddRange(new Control[] { confirmText, cancelRemove, confirmRemove });
            welcomeQuestion = NewLabel("登录 Windows 后，自动启动吃药记录？", nameFont, Ink);
            welcomeCaption = NewLabel("以后可以在齿轮设置里修改。", smallFont, Muted);
            welcomeRule = new Label { BackColor = Line };
            trayTipTitle = NewLabel("把胶囊图标放到任务栏", nameFont, Ink);
            trayTip = NewLabel("点右下角的箭头展开隐藏图标，箭头会朝下。按住胶囊图标，拖到箭头右侧的任务栏上，再松开鼠标。", bodyFont, Muted);
            welcomeError = NewLabel("", smallFont, Red);
            welcomeLater = NewButton("暂不开启", ButtonStyle.Quiet, delegate { ChangeStartup(false, true); });
            welcomeEnable = NewButton("开启自启", ButtonStyle.Primary, delegate { ChangeStartup(true, true); });
            onboarding.Controls.AddRange(new Control[]
            {
                welcomeQuestion, welcomeCaption, welcomeRule, trayTipTitle, trayTip, welcomeError,
                welcomeLater, welcomeEnable
            });
            Controls.AddRange(new Control[]
            {
                mark, title, settings, back, headerRule, today, editor, confirmation, onboarding
            });

            clock.Interval = 1000;
            clock.Tick += delegate { RefreshFromTracker(); };
            clock.Start();
            BuildRows();
            ApplyPage(startup.NeedsSetup ? Page.Welcome : Page.Today);
        }

        public void OpenAt(Rectangle trayIconBounds)
        {
            if (trayIconBounds.IsEmpty)
            {
                Rectangle work = Screen.PrimaryScreen.WorkingArea;
                trayIconBounds = new Rectangle(work.Right - 36, work.Bottom, 20, 20);
            }
            anchor = trayIconBounds;
            dpi = MonitorDpi(anchor.Location);
            RefreshFromTracker();
            ApplyPage(startup.NeedsSetup ? Page.Welcome : Page.Today);
            Show();
            Activate();
            if (page == Page.Welcome) welcomeLater.Focus();
        }

        public void RefreshFromTracker()
        {
            try
            {
                if (tracker.RefreshDay())
                {
                    current.Value = 0;
                    current.Text = "0";
                    countForDay = tracker.RecordingDay;
                    SetReceipt("");
                    RenderRows();
                    UpdateUndo();
                }
                lastRefreshError = null;
            }
            catch (IOException error)
            {
                ShowRefreshError(error);
            }
            catch (UnauthorizedAccessException error)
            {
                ShowRefreshError(error);
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ClassStyle |= 0x00020000;
                return parameters;
            }
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!anchor.Contains(Cursor.Position)) Hide();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData != Keys.Escape || picker.DroppedDown || unit.DroppedDown)
                return base.ProcessCmdKey(ref msg, keyData);
            if (page == Page.Today || page == Page.Welcome) Hide();
            else GoBack();
            return true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (GraphicsPath outline = Rounded(new Rectangle(0, 0, Width - 1, Height - 1), Px(15)))
            using (Pen pen = new Pen(Line))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.DrawPath(pen, outline);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                clock.Dispose();
                if (mark.Image != null) mark.Image.Dispose();
                bodyFont.Dispose();
                smallFont.Dispose();
                nameFont.Dispose();
                titleFont.Dispose();
                symbolFont.Dispose();
            }
            base.Dispose(disposing);
        }

        private Medicine SelectedMedicine
        {
            get
            {
                Medicine item = picker.SelectedItem as Medicine;
                return item == null ? null : tracker.Medicines.FirstOrDefault(medicine => medicine.Id == item.Id);
            }
        }

        private void OpenSettings()
        {
            RefreshFromTracker();
            ReadStartupSetting();
            string selectedId = SelectedMedicine == null ? null : SelectedMedicine.Id;
            fillingPicker = true;
            picker.Items.Clear();
            int selected = 0;
            foreach (Medicine medicine in tracker.Medicines)
            {
                if (medicine.Id == selectedId) selected = picker.Items.Count;
                picker.Items.Add(medicine);
            }
            picker.SelectedIndex = picker.Items.Count == 0 ? -1 : selected;
            fillingPicker = false;
            LoadFields(SelectedMedicine);
            ApplyPage(Page.Settings);
            startupCheck.Focus();
        }

        private void ReadStartupSetting()
        {
            startupError.Text = "";
            startupCheck.Enabled = TryStartupOperation(delegate { SetStartupCheck(startup.StartsWithWindows); },
                startupError, "无法读取开机自启状态。");
        }

        private void SetStartupCheck(bool enabled)
        {
            startupChecked = enabled;
            syncingStartup = true;
            startupCheck.Checked = enabled;
            syncingStartup = false;
        }

        private void ChangeStartup(bool enabled, bool duringWelcome)
        {
            Label errorLabel = duringWelcome ? welcomeError : startupError;
            errorLabel.Text = "";
            if (!TryStartupOperation(delegate { startup.SetStartWithWindows(enabled); }, errorLabel,
                "开机自启设置未能保存，请重试。"))
            {
                if (!duringWelcome) SetStartupCheck(startupChecked);
                if (!anchor.IsEmpty) LayoutAtAnchor();
                return;
            }
            SetStartupCheck(enabled);
            if (duringWelcome) ReturnToToday();
            else if (!anchor.IsEmpty) LayoutAtAnchor();
        }

        private static bool TryStartupOperation(Action action, Label errorLabel, string message)
        {
            try
            {
                action();
                return true;
            }
            catch (IOException) { errorLabel.Text = message; }
            catch (UnauthorizedAccessException) { errorLabel.Text = message; }
            catch (SecurityException) { errorLabel.Text = message; }
            catch (ArgumentException error) { errorLabel.Text = error.Message; }
            return false;
        }

        private void OpenAdd()
        {
            RefreshFromTracker();
            addReturnPage = page;
            LoadFields(null);
            ApplyPage(Page.Add);
            medicineName.Focus();
        }

        private void LoadFields(Medicine medicine)
        {
            countForDay = tracker.RecordingDay;
            medicineName.Text = medicine == null ? "" : medicine.Name;
            target.Value = medicine == null ? 1 : medicine.DailyTarget;
            current.Value = medicine == null ? 0 : medicine.TodayCount;
            amount.Text = medicine == null || !medicine.Amount.HasValue
                ? "" : medicine.Amount.Value.ToString(CultureInfo.CurrentCulture);
            unit.SelectedIndex = medicine == null || string.IsNullOrEmpty(medicine.Unit)
                ? 0 : unit.Items.IndexOf(medicine.Unit);
            selectedPeriods.Clear();
            if (medicine != null && medicine.Periods != null) selectedPeriods.UnionWith(medicine.Periods);
            RenderPeriods();
            editorError.Text = "";
        }

        private void TogglePeriod(string period)
        {
            if (!selectedPeriods.Remove(period))
            {
                if (period == "随时") selectedPeriods.Clear();
                else selectedPeriods.Remove("随时");
                selectedPeriods.Add(period);
            }
            RenderPeriods();
        }

        private void RenderPeriods()
        {
            for (int index = 0; index < PeriodNames.Length; index++)
            {
                bool selected = selectedPeriods.Contains(PeriodNames[index]);
                periods[index].Style = selected ? ButtonStyle.Selected : ButtonStyle.Border;
                periods[index].AccessibleDescription = selected ? "已选" : "未选";
            }
        }

        private void Save()
        {
            RefreshFromTracker();
            string name = medicineName.Text.Trim();
            if (name.Length == 0)
            {
                SetEditorError("请输入药名。", medicineName);
                return;
            }
            decimal? quantity = null;
            string text = amount.Text.Trim();
            if (text.Length != 0)
            {
                decimal parsed;
                if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out parsed)
                    || parsed <= 0 || parsed > CountLimit)
                {
                    SetEditorError("每次用量请输入大于 0 的数字。", amount);
                    return;
                }
                if (unit.SelectedIndex < 1)
                {
                    SetEditorError("请选择单位。", unit);
                    return;
                }
                quantity = parsed;
            }
            string id = page == Page.Add ? null : SelectedMedicine.Id;
            string doseUnit = quantity.HasValue ? unit.SelectedItem.ToString() : "";
            string[] timing = PeriodNames.Where(selectedPeriods.Contains).ToArray();
            PerformWrite(delegate
            {
                tracker.Save(id, name, (int)target.Value, (int)current.Value, quantity, doseUnit, timing, countForDay);
                SetReceipt((id == null ? "已新增 " : "已保存 ") + name);
                ReturnToToday();
            });
        }

        private void RequestRemove()
        {
            Medicine medicine = SelectedMedicine;
            if (medicine == null) return;
            confirmText.Text = "移除「" + medicine.Name + "」？";
            ApplyPage(Page.ConfirmRemove);
            cancelRemove.Focus();
        }

        private void Remove()
        {
            Medicine medicine = SelectedMedicine;
            if (medicine == null) return;
            PerformWrite(delegate
            {
                tracker.Remove(medicine.Id);
                SetReceipt("已移除 " + medicine.Name);
                ReturnToToday();
            });
        }

        private void Record(string id)
        {
            RefreshFromTracker();
            PerformWrite(delegate
            {
                if (tracker.Record(id))
                    SetReceipt("已记录 " + tracker.LastRecorded.Name);
                RenderRows();
                UpdateUndo();
            });
        }

        private void Undo()
        {
            RefreshFromTracker();
            Medicine medicine = tracker.LastRecorded;
            PerformWrite(delegate
            {
                if (medicine != null && tracker.Undo()) SetReceipt("已撤销 " + medicine.Name);
                RenderRows();
                UpdateUndo();
                MedicineRow row = rows.FirstOrDefault(item => medicine != null && item.Id == medicine.Id);
                if (row != null) row.RecordButton.Focus();
            });
        }

        private void GoBack()
        {
            if (page == Page.TrayHelp)
            {
                ApplyPage(Page.Settings);
                trayHelp.Focus();
            }
            else if (page == Page.ConfirmRemove)
            {
                ApplyPage(Page.Settings);
                remove.Focus();
            }
            else if (page == Page.Add && addReturnPage == Page.Settings)
            {
                OpenSettings();
            }
            else
            {
                ReturnToToday();
            }
        }

        private void ReturnToToday()
        {
            BuildRows();
            ApplyPage(Page.Today);
            settings.Focus();
        }

        private void BuildRows()
        {
            list.SuspendLayout();
            foreach (MedicineRow row in rows) row.Dispose();
            rows.Clear();
            foreach (Medicine medicine in tracker.Medicines)
            {
                MedicineRow row = new MedicineRow(this, medicine.Id);
                rows.Add(row);
                list.Controls.Add(row);
                row.Render(medicine);
            }
            list.ResumeLayout(false);
            UpdateUndo();
        }

        private void RenderRows()
        {
            IReadOnlyList<Medicine> medicines = tracker.Medicines;
            for (int index = 0; index < rows.Count; index++)
                rows[index].Render(medicines[index]);
        }

        private void UpdateUndo()
        {
            undo.Enabled = tracker.LastRecorded != null;
        }

        private void SetReceipt(string message)
        {
            receipt.Text = message;
        }

        private void SetEditorError(string message, Control control)
        {
            editorError.Text = message;
            if (control != null) control.Focus();
        }

        private void ShowRefreshError(Exception error)
        {
            if (lastRefreshError == error.Message) return;
            lastRefreshError = error.Message;
            ShowWriteError("无法更新今日记录。请检查数据文件是否可写。");
        }

        private void PerformWrite(Action action)
        {
            try
            {
                action();
            }
            catch (IOException)
            {
                ShowWriteError("保存失败。请检查数据文件是否可写。");
            }
            catch (UnauthorizedAccessException)
            {
                ShowWriteError("保存失败。没有写入数据文件的权限。");
            }
            catch (ArgumentException error)
            {
                ShowWriteError(error.Message);
            }
        }

        private void ShowWriteError(string message)
        {
            if (page == Page.Settings || page == Page.Add) SetEditorError(message, null);
            else if (page == Page.ConfirmRemove) confirmText.Text = message;
            else SetReceipt(message);
        }

        private void ApplyPage(Page next)
        {
            page = next;
            bool isToday = next == Page.Today;
            bool isSettings = next == Page.Settings;
            bool isAdding = next == Page.Add;
            bool isWelcome = next == Page.Welcome;
            bool isTrayHelp = next == Page.TrayHelp;
            bool hasMedicine = picker.Items.Count > 0;
            title.Text = isToday ? "吃药记录" : isAdding ? "新增药品"
                : isWelcome ? "首次启动" : isTrayHelp ? "托盘图标" : "设置";
            mark.Visible = isToday || isWelcome;
            settings.Visible = isToday;
            back.Visible = !isToday && !isWelcome;
            today.Visible = isToday;
            editor.Visible = isSettings || isAdding;
            confirmation.Visible = next == Page.ConfirmRemove;
            onboarding.Visible = isWelcome || isTrayHelp;
            welcomeQuestion.Visible = isWelcome;
            welcomeCaption.Visible = isWelcome;
            welcomeRule.Visible = isWelcome;
            welcomeLater.Visible = isWelcome;
            welcomeEnable.Visible = isWelcome;
            welcomeError.Visible = isWelcome;
            foreach (Control field in editor.Controls)
                field.Visible = isAdding || (isSettings && hasMedicine);
            picker.Visible = isSettings && hasMedicine;
            pickerLabel.Visible = isSettings && hasMedicine;
            add.Visible = isSettings;
            remove.Visible = isSettings && hasMedicine;
            startupCheck.Visible = isSettings;
            trayHelp.Visible = isSettings;
            startupRule.Visible = isSettings;
            startupError.Visible = isSettings;
            noMedicineSettings.Visible = isSettings && !hasMedicine;
            if (!anchor.IsEmpty) LayoutAtAnchor();
        }

        private void LayoutAtAnchor()
        {
            Rectangle work = Screen.FromRectangle(anchor).WorkingArea;
            int width = Math.Min(Px(370), work.Width - Px(16));
            int rowWidth = width - Px(26);
            int rowHeight = rows.Sum(row => row.MeasureHeight(rowWidth));
            int headerHeight = Px(58);
            int footerHeight = Px(52);
            int maximum = work.Height - Px(18);
            int bodyHeight;
            switch (page)
            {
                case Page.Today: bodyHeight = (rows.Count == 0 ? Px(116) : rowHeight) + footerHeight; break;
                case Page.ConfirmRemove: bodyHeight = Px(145); break;
                case Page.Welcome: bodyHeight = Px(242); break;
                case Page.TrayHelp: bodyHeight = Px(120); break;
                default: bodyHeight = EditorHeight(page == Page.Add); break;
            }
            int desired = headerHeight + bodyHeight + 1;
            int height = Math.Min(desired, maximum);
            int right = anchor.Right + Px(6);
            int x = Clamp(right - width, work.Left + Px(6), work.Right - width - Px(6));
            int y = Clamp(anchor.Top - height - Px(7), work.Top + Px(6), work.Bottom - height - Px(6));
            if (anchor.Bottom <= work.Top + Px(5))
                y = Math.Min(work.Bottom - height - Px(6), anchor.Bottom + Px(7));

            SuspendLayout();
            SetBounds(x, y, width, height);
            using (GraphicsPath outline = Rounded(new Rectangle(0, 0, width, height), Px(15)))
            {
                Region previous = Region;
                Region = new Region(outline);
                if (previous != null) previous.Dispose();
            }
            Place(mark, 13, 12, 34, 34);
            Place(back, 10, 10, 38, 38);
            title.SetBounds(Px(56), 0, width - Px(111), headerHeight);
            settings.SetBounds(width - Px(49), Px(10), Px(38), Px(38));
            headerRule.SetBounds(1, headerHeight - 1, width - 2, 1);

            int contentHeight = height - headerHeight;
            today.SetBounds(1, headerHeight, width - 2, contentHeight - 1);
            editor.SetBounds(1, headerHeight, width - 2, contentHeight - 1);
            confirmation.SetBounds(1, headerHeight, width - 2, contentHeight - 1);
            onboarding.SetBounds(1, headerHeight, width - 2, contentHeight - 1);
            if (page == Page.Today) LayoutToday(width - 2, contentHeight - 1, rowHeight, footerHeight);
            else if (page == Page.ConfirmRemove) LayoutConfirmation(width - 2);
            else if (page == Page.Welcome || page == Page.TrayHelp)
                LayoutOnboarding(width - 2, contentHeight - 1, bodyHeight);
            else LayoutEditor(width - 2, contentHeight - 1);
            ResumeLayout(false);
            Invalidate();
        }

        private void LayoutToday(int width, int height, int rowHeight, int footerHeight)
        {
            int listHeight = Math.Max(0, height - footerHeight);
            list.SetBounds(Px(12), 0, width - Px(24), listHeight);
            list.AutoScrollPosition = Point.Empty;
            int usableWidth = list.Width - (rowHeight > listHeight ? Px(18) : 0);
            int top = 0;
            for (int index = 0; index < rows.Count; index++)
            {
                MedicineRow row = rows[index];
                int nextHeight = row.MeasureHeight(usableWidth);
                row.Arrange(usableWidth, nextHeight, index > 0);
                row.Top = top;
                top += nextHeight;
            }
            list.AutoScrollMinSize = new Size(0, top);
            bool hasRows = rows.Count > 0;
            list.Visible = hasRows;
            empty.Visible = !hasRows;
            emptyAdd.Visible = !hasRows;
            empty.SetBounds(0, Px(17), width, Px(24));
            emptyAdd.SetBounds((width - Px(106)) / 2, Px(46), Px(106), Px(38));

            footer.SetBounds(0, listHeight, width, footerHeight);
            footerRule.SetBounds(0, 0, width, 1);
            receipt.SetBounds(Px(12), 1, width - Px(133), footerHeight - 2);
            undo.SetBounds(width - Px(123), Px(6), Px(116), Px(38));
        }

        private void LayoutEditor(int width, int height)
        {
            bool adding = page == Page.Add;
            int needed = EditorHeight(adding);
            int left = Px(13);
            int inner = width - 2 * left - (needed > height ? Px(18) : 0);
            editor.AutoScrollPosition = Point.Empty;
            int y = Px(11);
            int gap = Px(9);
            int half = (inner - gap) / 2;
            if (!adding)
            {
                startupCheck.SetBounds(left, y, inner - Px(125), Px(34));
                trayHelp.SetBounds(left + inner - Px(112), y, Px(112), Px(34));
                y += Px(42);
                startupError.Visible = startupError.Text.Length != 0;
                if (startupError.Text.Length != 0)
                {
                    startupError.SetBounds(left, y, inner, Px(24));
                    y += Px(24);
                }
                startupRule.SetBounds(left, y, inner, 1);
                y += Px(10);
                if (picker.Items.Count == 0)
                {
                    noMedicineSettings.SetBounds(left, y + Px(4), inner - Px(110), Px(33));
                    add.SetBounds(left + inner - Px(99), y + Px(4), Px(99), Px(33));
                    editor.AutoScrollMinSize = new Size(0, needed);
                    return;
                }
                int pickerWidth = inner - Px(108);
                Field(pickerLabel, picker, left, y, pickerWidth);
                add.SetBounds(left + pickerWidth + gap, y + Px(18), Px(99), Px(29));
                y += Px(53);
            }
            Field(nameLabel, medicineName, left, y, inner);
            y += Px(53);
            Field(targetLabel, target, left, y, half);
            Field(countLabel, current, left + half + gap, y, inner - half - gap);
            y += Px(53);
            int amountWidth = inner - Px(108);
            Field(amountLabel, amount, left, y, amountWidth);
            Field(unitLabel, unit, left + amountWidth + gap, y, inner - amountWidth - gap);
            y += Px(53);
            periodLabel.SetBounds(left, y, inner, Px(18));
            int periodGap = Px(6);
            int periodWidth = (inner - periodGap * 3) / 4;
            for (int index = 0; index < periods.Length; index++)
                periods[index].SetBounds(left + index * (periodWidth + periodGap), y + Px(18), periodWidth, Px(32));
            y += Px(53);
            editorError.SetBounds(left, y, inner, Px(26));
            y += Px(26);
            int right = left + inner;
            remove.SetBounds(left, y, Px(86), Px(37));
            cancel.SetBounds(right - Px(134), y, Px(53), Px(37));
            save.SetBounds(right - Px(75), y, Px(75), Px(37));
            editor.AutoScrollMinSize = new Size(0, y + Px(47));
        }

        private int EditorHeight(bool adding)
        {
            int editorHeight = Px(11) + Px(53) * (adding ? 4 : 5) + Px(26) + Px(47);
            if (adding) return editorHeight;
            int startupHeight = Px(42) + Px(10) + (startupError.Text.Length == 0 ? 0 : Px(24));
            return startupHeight + (picker.Items.Count == 0 ? Px(11) + Px(47) : editorHeight);
        }

        private void LayoutConfirmation(int width)
        {
            confirmText.SetBounds(Px(14), Px(9), width - Px(28), Px(70));
            cancelRemove.SetBounds(width - Px(171), Px(91), Px(67), Px(38));
            confirmRemove.SetBounds(width - Px(100), Px(91), Px(86), Px(38));
        }

        private void LayoutOnboarding(int width, int height, int desired)
        {
            onboarding.AutoScrollPosition = Point.Empty;
            int left = Px(14);
            int inner = width - 2 * left - (desired > height ? Px(18) : 0);
            int tipTop = page == Page.Welcome ? Px(76) : Px(10);
            welcomeQuestion.SetBounds(left, Px(10), inner, Px(33));
            welcomeCaption.SetBounds(left, Px(43), inner, Px(22));
            welcomeRule.SetBounds(left, Px(72), inner, 1);
            trayTipTitle.SetBounds(left, tipTop, inner, Px(27));
            trayTip.SetBounds(left, tipTop + Px(27), inner, Px(65));
            welcomeError.SetBounds(left, Px(172), inner, Px(23));
            welcomeLater.SetBounds(left + inner - Px(189), Px(197), Px(86), Px(37));
            welcomeEnable.SetBounds(left + inner - Px(97), Px(197), Px(97), Px(37));
            onboarding.AutoScrollMinSize = new Size(0, desired);
        }

        private void Field(Label label, Control input, int x, int y, int width)
        {
            label.SetBounds(x, y, width, Px(18));
            input.SetBounds(x, y + Px(18), width, Px(29));
        }

        private ActionButton NewButton(string text, ButtonStyle style, Action click)
        {
            ActionButton button = new ActionButton(text, bodyFont) { Style = style };
            button.Click += delegate { click(); };
            return button;
        }

        private static NumericUpDown CountField(int minimum)
        {
            return new NumericUpDown { Minimum = minimum, Maximum = CountLimit };
        }

        private static Label NewLabel(string text, Font font, Color color)
        {
            return new Label { Text = text, Font = font, ForeColor = color, TextAlign = ContentAlignment.MiddleLeft };
        }

        private void Place(Control control, int x, int y, int width, int height)
        {
            control.SetBounds(Px(x), Px(y), Px(width), Px(height));
        }

        private int Px(int value)
        {
            return (int)Math.Round(value * dpi / 96.0);
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            return Math.Max(minimum, Math.Min(value, maximum));
        }

        private static GraphicsPath Rounded(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int diameter = Math.Min(2 * radius, Math.Min(bounds.Width, bounds.Height));
            if (diameter < 2)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static int MonitorDpi(Point point)
        {
            uint horizontal;
            uint vertical;
            IntPtr monitor = MonitorFromPoint(point, 2);
            return GetDpiForMonitor(monitor, 0, out horizontal, out vertical) == 0 ? (int)horizontal : 96;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(Point point, uint flags);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

        private sealed class MedicineRow : Panel
        {
            private readonly TrackerWindow window;
            private readonly Label name;
            private readonly Label counts;
            private readonly Label details;
            private readonly Label separator;
            public readonly string Id;
            public readonly ActionButton RecordButton;

            public MedicineRow(TrackerWindow window, string id)
            {
                this.window = window;
                Id = id;
                name = NewLabel("", window.nameFont, Ink);
                counts = NewLabel("", window.smallFont, Muted);
                details = NewLabel("", window.smallFont, Muted);
                separator = new Label { BackColor = Line };
                RecordButton = window.NewButton("记一次", ButtonStyle.Primary, delegate { window.Record(Id); });
                Controls.AddRange(new Control[] { name, counts, details, separator, RecordButton });
            }

            public void Render(Medicine medicine)
            {
                name.Text = medicine.Name;
                counts.Text = string.Format("今天已吃 {0} 次 · 每天 {1} 次", medicine.TodayCount, medicine.DailyTarget);
                List<string> information = new List<string>();
                if (medicine.Amount.HasValue)
                    information.Add("每次 " + medicine.Amount.Value.ToString(CultureInfo.CurrentCulture) + " " + medicine.Unit);
                if (medicine.Periods != null && medicine.Periods.Length > 0)
                    information.Add(string.Join("、", medicine.Periods));
                details.Text = string.Join(" · ", information);
                bool complete = medicine.TodayCount >= medicine.DailyTarget;
                RecordButton.Text = complete ? "吃完啦" : "记一次";
                RecordButton.AccessibleName = medicine.Name + "，" + RecordButton.Text;
                RecordButton.Style = complete ? ButtonStyle.Complete : ButtonStyle.Primary;
                RecordButton.Enabled = !complete;
            }

            public int MeasureHeight(int width)
            {
                int textWidth = Math.Max(1, width - window.Px(98));
                int total = TextHeight(name, textWidth) + TextHeight(counts, textWidth);
                if (details.Text.Length > 0) total += TextHeight(details, textWidth);
                return Math.Max(window.Px(58), total + window.Px(13));
            }

            public void Arrange(int width, int height, bool drawSeparator)
            {
                Size = new Size(width, height);
                int textWidth = Math.Max(1, width - window.Px(98));
                int nameHeight = TextHeight(name, textWidth);
                int countHeight = TextHeight(counts, textWidth);
                int detailHeight = details.Text.Length == 0 ? 0 : TextHeight(details, textWidth);
                int top = (height - nameHeight - countHeight - detailHeight) / 2;
                name.SetBounds(0, top, textWidth, nameHeight);
                counts.SetBounds(0, top + nameHeight, textWidth, countHeight);
                details.SetBounds(0, top + nameHeight + countHeight, textWidth, detailHeight);
                details.Visible = detailHeight > 0;
                RecordButton.SetBounds(width - window.Px(88), (height - window.Px(42)) / 2, window.Px(88), window.Px(42));
                separator.SetBounds(0, 0, width, 1);
                separator.Visible = drawSeparator;
            }

            private static int TextHeight(Label label, int width)
            {
                return TextRenderer.MeasureText(label.Text, label.Font, new Size(width, 0),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height + 2;
            }
        }

        private sealed class ActionButton : Button
        {
            private ButtonStyle style;
            private bool hover;
            private bool pressed;

            public ActionButton(string text, Font font)
            {
                Text = text;
                Font = font;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                UseMnemonic = false;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            public ButtonStyle Style
            {
                get { return style; }
                set { style = value; Invalidate(); }
            }

            protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
            protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
            protected override void OnEnabledChanged(EventArgs e) { pressed = false; Invalidate(); base.OnEnabledChanged(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Color background = Enabled && hover ? Soft : Paper;
                Color foreground = Enabled ? Ink : Color.FromArgb(128, 144, 136);
                Color border = Color.Transparent;
                switch (style)
                {
                    case ButtonStyle.Primary:
                        background = hover || pressed ? DarkGreen : Green;
                        foreground = Color.White;
                        break;
                    case ButtonStyle.Complete:
                        background = Completed;
                        foreground = CompletedText;
                        break;
                    case ButtonStyle.Selected:
                        background = Completed;
                        foreground = CompletedText;
                        border = Green;
                        break;
                    case ButtonStyle.Border:
                        border = Line;
                        break;
                    case ButtonStyle.Remove:
                        foreground = Red;
                        break;
                }
                e.Graphics.Clear(Paper);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle bounds = new Rectangle(1, 1, Width - 3, Height - 3);
                if (bounds.Width < 1 || bounds.Height < 1) return;
                using (GraphicsPath path = Rounded(bounds, Math.Max(5, Height / 5)))
                using (Brush brush = new SolidBrush(background))
                {
                    e.Graphics.FillPath(brush, path);
                    if (border != Color.Transparent)
                        using (Pen pen = new Pen(border)) e.Graphics.DrawPath(pen, path);
                }
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, foreground,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(bounds, -3, -3), foreground, background);
            }
        }
    }
}
