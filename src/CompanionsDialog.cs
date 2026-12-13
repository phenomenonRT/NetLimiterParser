using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace NetLimiterParser
{
    /// <summary>
    /// Список программ, которые общались с выбранной программой через localhost.
    /// Позволяет отметить компаньонов галочками и добавить их в категорию исходной программы.
    /// </summary>
    internal sealed class CompanionsDialog : Form
    {
        private readonly string _category;
        private readonly List<CompanionRow> _rows;
        private readonly Func<string, IList<CompanionRow>, string> _addToCategory;
        private readonly bool _canAssignCategory;
        private readonly BufferedDataGridView _grid;
        private readonly RoundButton _btnAdd;
        private readonly RoundButton _btnSelectAll;
        private readonly RoundButton _btnClear;
        private readonly ToolTip _tips;
        private bool _suppressCheckUpdates;

        public CompanionsDialog(
            AppAggregate source,
            string category,
            List<CompanionRow> rows,
            Func<string, IList<CompanionRow>, string> addToCategory)
        {
            _category = (category ?? "").Trim();
            _rows = rows ?? new List<CompanionRow>();
            _addToCategory = addToCategory;

            bool fallback = string.Equals(_category, "Другое", StringComparison.OrdinalIgnoreCase);
            _canAssignCategory = _category.Length > 0 && !fallback;

            _tips = new ToolTip();
            _tips.AutoPopDelay = 15000;
            _tips.InitialDelay = 350;
            _tips.ReshowDelay = 100;

            Text = "Программы-компаньоны (localhost)";
            Font = Theme.FontUi;
            BackColor = Theme.Bg;
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = true;
            MinimizeBox = false;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1120, 620);
            MinimumSize = new Size(860, 480);

            string sourceName = source == null ? "" : DisplayNames.FromPath(source.AppPath);
            string sourcePath = source == null ? "" : source.AppPath;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 66f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58f));
            root.Margin = new Padding(0);
            Controls.Add(root);

            GradientPanel header = new GradientPanel();
            header.Dock = DockStyle.Fill;
            header.Margin = new Padding(0);
            root.Controls.Add(header, 0, 0);

            Label title = Ui.Label("Программы-компаньоны (localhost)", Theme.FontSection, Color.White);
            title.SetBounds(18, 8, 900, 26);
            title.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            header.Controls.Add(title);

            Label subtitle = Ui.Label(
                "«" + sourceName + "» и другие программы, связанные через 127.0.0.1 / ::1",
                Theme.FontUiSmall, Color.FromArgb(203, 213, 225));
            subtitle.SetBounds(18, 34, 900, 20);
            subtitle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            subtitle.AutoEllipsis = true;
            header.Controls.Add(subtitle);

            header.Resize += delegate
            {
                int width = Math.Max(120, header.ClientSize.Width - 36);
                title.Width = width;
                subtitle.Width = width;
            };

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.BackColor = Theme.Bg;
            body.Padding = new Padding(16, 10, 16, 8);
            body.Margin = new Padding(0);
            root.Controls.Add(body, 0, 1);

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 3;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));
            layout.Margin = new Padding(0);
            body.Controls.Add(layout);

            Label sourceLabel = Ui.Label("Исходная: " + sourcePath, Theme.FontBold, Theme.Text);
            sourceLabel.Dock = DockStyle.Fill;
            sourceLabel.TextAlign = ContentAlignment.MiddleLeft;
            sourceLabel.AutoEllipsis = true;

            TableLayoutPanel summary = new TableLayoutPanel();
            summary.Dock = DockStyle.Fill;
            summary.ColumnCount = 1;
            summary.RowCount = 2;
            summary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            summary.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            summary.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            summary.Margin = new Padding(0);
            summary.Padding = new Padding(0);
            layout.Controls.Add(summary, 0, 0);
            summary.Controls.Add(sourceLabel, 0, 0);

            long links = 0;
            int addable = 0;
            foreach (CompanionRow row in _rows)
            {
                if (row == null) continue;
                links += row.Connections;
                if (_canAssignCategory && row.CanAddRule && !row.AlreadyInCategory) addable++;
            }

            string categoryText = _category.Length == 0 ? "не определена" : _category;
            string addableText = _canAssignCategory ? Theme.FormatCount(addable) : "—";
            Label summaryLabel = Ui.Label(
                "Категория: " + categoryText +
                " · найдено: " + Theme.FormatCount(_rows.Count) +
                " · связей: " + Theme.FormatCount(links) +
                " · можно добавить: " + addableText,
                Theme.FontUiSmall, Theme.Muted);
            summaryLabel.Dock = DockStyle.Fill;
            summaryLabel.TextAlign = ContentAlignment.MiddleLeft;
            summaryLabel.AutoEllipsis = true;
            summary.Controls.Add(summaryLabel, 0, 1);

            _grid = new BufferedDataGridView();
            _grid.Dock = DockStyle.Fill;
            _grid.Margin = new Padding(0);
            _grid.MultiSelect = false;
            _grid.ReadOnly = false;
            _grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            _grid.EmptyText = "Связей через localhost не найдено";
            _grid.EmptyHint = "Попробуйте увеличить период или изменить фильтр протокола";
            layout.Controls.Add(_grid, 0, 1);

            Label hint = Ui.Label(
                "Связь — по встречным портам в 127.0.0.1/::1. Правило «Процесс» (по имени файла) сохраняется в categories.json.",
                Theme.FontUiSmall, Theme.Muted);
            hint.Dock = DockStyle.Fill;
            hint.TextAlign = ContentAlignment.MiddleLeft;
            hint.AutoEllipsis = true;
            layout.Controls.Add(hint, 0, 2);

            Panel footer = new Panel();
            footer.Dock = DockStyle.Fill;
            footer.Margin = new Padding(0);
            footer.BackColor = Theme.Bg;
            footer.Padding = new Padding(16, 12, 16, 12);
            root.Controls.Add(footer, 0, 2);

            TableLayoutPanel footerLayout = new TableLayoutPanel();
            footerLayout.Dock = DockStyle.Fill;
            footerLayout.ColumnCount = 2;
            footerLayout.RowCount = 1;
            footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            footerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            footerLayout.Margin = new Padding(0);
            footerLayout.Padding = new Padding(0);
            footer.Controls.Add(footerLayout);

            FlowLayoutPanel leftButtons = new FlowLayoutPanel();
            leftButtons.AutoSize = true;
            leftButtons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            leftButtons.Anchor = AnchorStyles.Left;
            leftButtons.FlowDirection = FlowDirection.LeftToRight;
            leftButtons.WrapContents = false;
            leftButtons.Margin = new Padding(0);
            leftButtons.Padding = new Padding(0);
            footerLayout.Controls.Add(leftButtons, 0, 0);

            FlowLayoutPanel rightButtons = new FlowLayoutPanel();
            rightButtons.Dock = DockStyle.Fill;
            rightButtons.FlowDirection = FlowDirection.RightToLeft;
            rightButtons.WrapContents = false;
            rightButtons.Margin = new Padding(0);
            rightButtons.Padding = new Padding(0);
            footerLayout.Controls.Add(rightButtons, 1, 0);

            _btnSelectAll = new RoundButton();
            _btnSelectAll.Text = "Отметить все";
            _btnSelectAll.Quiet = true;
            _btnSelectAll.Size = new Size(116, 34);
            _btnSelectAll.Margin = new Padding(0, 0, 8, 0);
            _btnSelectAll.Click += delegate { SetAllChecks(true); };
            leftButtons.Controls.Add(_btnSelectAll);

            _btnClear = new RoundButton();
            _btnClear.Text = "Снять все";
            _btnClear.Quiet = true;
            _btnClear.Size = new Size(96, 34);
            _btnClear.Margin = new Padding(0);
            _btnClear.Click += delegate { SetAllChecks(false); };
            leftButtons.Controls.Add(_btnClear);

            RoundButton close = new RoundButton();
            close.Text = "Закрыть";
            close.Quiet = true;
            close.Size = new Size(96, 34);
            close.Margin = new Padding(8, 0, 0, 0);
            close.Click += delegate { Close(); };
            rightButtons.Controls.Add(close);
            CancelButton = close;

            RoundButton copy = new RoundButton();
            copy.Text = "Копировать путь";
            copy.Quiet = true;
            copy.Size = new Size(142, 34);
            copy.Margin = new Padding(8, 0, 0, 0);
            copy.Click += delegate { CopyCheckedPaths(); };
            rightButtons.Controls.Add(copy);

            _btnAdd = new RoundButton();
            _btnAdd.Primary = true;
            _btnAdd.Size = new Size(286, 34);
            _btnAdd.Margin = new Padding(8, 0, 0, 0);
            _btnAdd.Click += delegate { AddCheckedToCategory(); };
            rightButtons.Controls.Add(_btnAdd);

            BuildColumns();
            FillRows();

            _grid.CurrentCellDirtyStateChanged += delegate
            {
                if (_grid.IsCurrentCellDirty)
                    _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            _grid.CellValueChanged += delegate(object sender, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == 0)
                    HandleCheckChanged();
            };
            _grid.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == 0) ToggleRow(e.RowIndex);
            };

            _tips.SetToolTip(sourceLabel, sourcePath);
            _tips.SetToolTip(subtitle, sourcePath);
            _tips.SetToolTip(copy, "Скопировать полные пути отмеченных программ.");
            _tips.SetToolTip(_btnSelectAll, "Отметить всех компаньонов, которых можно добавить.");
            _tips.SetToolTip(_btnClear, "Снять все отметки.");

            FormClosed += delegate { _tips.Dispose(); };

            UpdateAddButton();
        }

        private void BuildColumns()
        {
            DataGridViewCheckBoxColumn pick = new DataGridViewCheckBoxColumn();
            pick.Name = "companionPick";
            pick.HeaderText = "";
            pick.Width = 38;
            pick.MinimumWidth = 38;
            pick.SortMode = DataGridViewColumnSortMode.NotSortable;
            pick.ThreeState = false;
            pick.ReadOnly = false;
            pick.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            pick.HeaderCell.ToolTipText = "Отметьте программы, которые нужно добавить в категорию";
            _grid.Columns.Add(pick);

            DataGridViewTextBoxColumn app = new DataGridViewTextBoxColumn();
            app.Name = "companionApp";
            app.HeaderText = "Программа";
            app.Width = 176;
            app.MinimumWidth = 120;
            app.SortMode = DataGridViewColumnSortMode.Automatic;
            app.DefaultCellStyle.Font = Theme.FontBold;
            _grid.Columns.Add(app);

            DataGridViewTextBoxColumn category = new DataGridViewTextBoxColumn();
            category.Name = "companionCategory";
            category.HeaderText = "Категория";
            category.Width = 120;
            category.MinimumWidth = 90;
            category.SortMode = DataGridViewColumnSortMode.Automatic;
            _grid.Columns.Add(category);

            DataGridViewTextBoxColumn endpoints = new DataGridViewTextBoxColumn();
            endpoints.Name = "companionEndpoints";
            endpoints.HeaderText = "Связь с исходной программой";
            endpoints.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            endpoints.FillWeight = 130f;
            endpoints.MinimumWidth = 200;
            endpoints.SortMode = DataGridViewColumnSortMode.NotSortable;
            _grid.Columns.Add(endpoints);

            DataGridViewTextBoxColumn protocols = new DataGridViewTextBoxColumn();
            protocols.Name = "companionProtocols";
            protocols.HeaderText = "Протоколы";
            protocols.Width = 78;
            protocols.MinimumWidth = 66;
            protocols.SortMode = DataGridViewColumnSortMode.Automatic;
            _grid.Columns.Add(protocols);

            DataGridViewTextBoxColumn connections = new DataGridViewTextBoxColumn();
            connections.Name = "companionConnections";
            connections.HeaderText = "Соединений";
            connections.Width = 82;
            connections.MinimumWidth = 74;
            connections.SortMode = DataGridViewColumnSortMode.Automatic;
            connections.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _grid.Columns.Add(connections);

            DataGridViewTextBoxColumn traffic = new DataGridViewTextBoxColumn();
            traffic.Name = "companionTraffic";
            traffic.HeaderText = "Трафик";
            traffic.Width = 96;
            traffic.MinimumWidth = 80;
            traffic.SortMode = DataGridViewColumnSortMode.Automatic;
            traffic.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            traffic.HeaderCell.ToolTipText = "Суммарный трафик. Наведите на ячейку, чтобы увидеть вход и исход.";
            _grid.Columns.Add(traffic);

            DataGridViewTextBoxColumn last = new DataGridViewTextBoxColumn();
            last.Name = "companionLast";
            last.HeaderText = "Последняя активность";
            last.Width = 138;
            last.MinimumWidth = 118;
            last.SortMode = DataGridViewColumnSortMode.Automatic;
            _grid.Columns.Add(last);

            DataGridViewTextBoxColumn state = new DataGridViewTextBoxColumn();
            state.Name = "companionState";
            state.HeaderText = "В категории";
            state.Width = 96;
            state.MinimumWidth = 84;
            state.SortMode = DataGridViewColumnSortMode.Automatic;
            state.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _grid.Columns.Add(state);

            foreach (DataGridViewColumn column in _grid.Columns)
            {
                if (!string.Equals(column.Name, "companionPick", StringComparison.Ordinal))
                    column.ReadOnly = true;
            }

            _grid.CellFormatting += delegate(object sender, DataGridViewCellFormattingEventArgs e)
            {
                if (e.RowIndex < 0 || e.Value == null) return;

                string name = _grid.Columns[e.ColumnIndex].Name;
                if (name == "companionTraffic")
                {
                    if (e.Value is long)
                    {
                        e.Value = Theme.FormatBytes((long)e.Value);
                        e.FormattingApplied = true;
                    }
                }
                else if (name == "companionConnections")
                {
                    if (e.Value is long)
                    {
                        e.Value = Theme.FormatCount((long)e.Value);
                        e.FormattingApplied = true;
                    }
                }
                else if (name == "companionState")
                {
                    string text = e.Value as string;
                    if (string.Equals(text, "Да", StringComparison.Ordinal))
                        e.CellStyle.ForeColor = Theme.Green;
                    else if (string.Equals(text, "—", StringComparison.Ordinal))
                        e.CellStyle.ForeColor = Theme.Muted;
                }
            };
        }

        private void FillRows()
        {
            _suppressCheckUpdates = true;
            try
            {
                foreach (CompanionRow companion in _rows)
                {
                    if (companion == null) continue;

                    bool checkable = _canAssignCategory &&
                        companion.CanAddRule && !companion.AlreadyInCategory;

                    string state;
                    if (companion.AlreadyInCategory)
                        state = "Да";
                    else if (companion.CanAddRule)
                        state = "Нет";
                    else
                        state = "—";

                    int index = _grid.Rows.Add(
                        checkable,
                        DisplayNames.FromPath(companion.AppPath),
                        string.IsNullOrEmpty(companion.Category) ? "—" : companion.Category,
                        companion.Endpoints,
                        companion.Protocols,
                        companion.Connections,
                        companion.TotalBytes,
                        IpTools.FormatLocal(companion.LastUtc),
                        state);

                    DataGridViewRow row = _grid.Rows[index];
                    row.Tag = companion;

                    DataGridViewCell pick = row.Cells[0];
                    pick.ReadOnly = !checkable;
                    if (!checkable) pick.Style.ForeColor = Theme.Muted;

                    if (companion.AlreadyInCategory)
                        pick.ToolTipText = "Уже входит в категорию исходной программы";
                    else if (!companion.CanAddRule)
                        pick.ToolTipText = "Для этой программы нельзя создать правило «Процесс»";
                    else if (!_canAssignCategory)
                        pick.ToolTipText = "Сначала назначьте категорию исходной программе";
                    else
                        pick.ToolTipText = "Отметьте программу, чтобы добавить её в категорию";

                    row.Cells[1].ToolTipText = companion.AppPath;
                    row.Cells[3].ToolTipText = companion.Endpoints;
                    row.Cells[6].ToolTipText =
                        "Вход: " + Theme.FormatBytes(companion.InBytes) +
                        " · Исход: " + Theme.FormatBytes(companion.OutBytes) +
                        " · Всего: " + Theme.FormatBytes(companion.TotalBytes);
                    row.Cells[8].ToolTipText = companion.AlreadyInCategory
                        ? "Программа уже определяется в категории исходной программы"
                        : "";
                }
            }
            finally
            {
                _suppressCheckUpdates = false;
            }
        }

        private void HandleCheckChanged()
        {
            if (_suppressCheckUpdates) return;
            UpdateAddButton();
        }

        private void ToggleRow(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _grid.Rows.Count) return;

            DataGridViewCell pick = _grid.Rows[rowIndex].Cells[0];
            if (pick.ReadOnly) return;

            pick.Value = !(pick.Value is bool && (bool)pick.Value);
        }

        private void SetAllChecks(bool value)
        {
            if (!_canAssignCategory) return;

            _suppressCheckUpdates = true;
            try
            {
                foreach (DataGridViewRow row in _grid.Rows)
                {
                    if (row.IsNewRow) continue;

                    DataGridViewCell pick = row.Cells[0];
                    if (pick.ReadOnly) continue;
                    pick.Value = value;
                }
            }
            finally
            {
                _suppressCheckUpdates = false;
            }

            UpdateAddButton();
        }

        private List<CompanionRow> CheckedCompanions()
        {
            List<CompanionRow> selected = new List<CompanionRow>();

            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.IsNewRow) continue;

                object value = row.Cells[0].Value;
                if (!(value is bool) || !(bool)value) continue;

                CompanionRow companion = row.Tag as CompanionRow;
                if (companion == null) continue;
                if (companion.AlreadyInCategory || !companion.CanAddRule) continue;
                if (!selected.Contains(companion)) selected.Add(companion);
            }

            return selected;
        }

        private void UpdateAddButton()
        {
            if (_btnAdd == null) return;

            if (_btnSelectAll != null) _btnSelectAll.Enabled = _canAssignCategory;
            if (_btnClear != null) _btnClear.Enabled = _canAssignCategory;

            if (!_canAssignCategory)
            {
                _btnAdd.Text = "Сначала назначьте категорию";
                _btnAdd.Enabled = false;
                _tips.SetToolTip(_btnAdd, "Категория исходной программы не определена или равна «Другое».");
                return;
            }

            int count = CheckedCompanions().Count;
            _btnAdd.Text = count > 1
                ? "Добавить в «" + _category + "» (" + Theme.FormatCount(count) + ")"
                : "Добавить в «" + _category + "»";
            _btnAdd.Enabled = _addToCategory != null && count > 0;

            _tips.SetToolTip(_btnAdd,
                count > 0
                    ? "Добавить отмеченные программы (" + Theme.FormatCount(count) +
                      ") в категорию «" + _category + "» и сохранить categories.json."
                    : "Отметьте хотя бы одну программу.");
        }

        private void AddCheckedToCategory()
        {
            if (!_canAssignCategory || _addToCategory == null || _btnAdd == null || !_btnAdd.Enabled)
                return;

            List<CompanionRow> selected = CheckedCompanions();
            if (selected.Count == 0) return;

            string error = _addToCategory(_category, selected);
            if (!string.IsNullOrEmpty(error))
            {
                MessageBox.Show(this, error, "Программы-компаньоны",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                UpdateAddButton();
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void CopyCheckedPaths()
        {
            List<CompanionRow> selected = CheckedCompanions();
            if (selected.Count == 0 && _grid.CurrentRow != null)
            {
                CompanionRow current = _grid.CurrentRow.Tag as CompanionRow;
                if (current != null) selected.Add(current);
            }

            if (selected.Count == 0) return;

            StringBuilder text = new StringBuilder();
            foreach (CompanionRow row in selected)
            {
                if (text.Length > 0) text.AppendLine();
                text.Append(row.AppPath ?? "");
            }

            try
            {
                Clipboard.SetText(text.ToString());
            }
            catch (Exception ex)
            {
                Log.Error("Не удалось скопировать пути программ-компаньонов.", ex);
            }
        }
    }
}
