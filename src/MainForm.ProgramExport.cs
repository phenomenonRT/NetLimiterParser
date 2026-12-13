using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NetLimiterParser
{
    internal sealed partial class MainForm
    {
        private const int ProgramExportFull = 0;
        private const int ProgramExportIps = 1;
        private const int ProgramExportDomains = 2;
        private const int ProgramExportCustom = 3;

        private void ShowProgramExportMenu(Control anchor)
        {
            AppAggregate selected = _appsGrid != null ? _appsGrid.SelectedItem : null;
            int appId = selected != null ? selected.AppId : _appFilterId;
            string appPath = selected != null ? selected.AppPath : _appFilterName;
            string category = ResolveExportCategory(selected);

            ContextMenuStrip menu = Ui.CreateMenu();
            if (appId > 0)
                AddProgramExportItems(menu.Items, appId, appPath);

            if (!string.IsNullOrEmpty(category))
            {
                if (menu.Items.Count > 0) menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(CreateCategoryExportMenuItem(category));
            }

            if (menu.Items.Count == 0)
            {
                SetStatus("Выберите программу или категорию для экспорта.");
                return;
            }

            menu.Show(anchor, new Point(0, anchor.Height));
        }

        private string ResolveExportCategory(AppAggregate selected)
        {
            if (!string.IsNullOrEmpty(_categoryFilter)) return _categoryFilter;

            if (selected != null && selected.AppId > 0 && !string.IsNullOrEmpty(selected.Category))
                return selected.Category;

            int appId = selected != null ? selected.AppId : _appFilterId;
            if (appId > 0 && _appRows != null)
            {
                foreach (AppAggregate row in _appRows)
                {
                    if (row.AppId == appId && !string.IsNullOrEmpty(row.Category))
                        return row.Category;
                }
            }

            return null;
        }

        private ToolStripMenuItem CreateProgramExportMenuItem(Func<int> appId, Func<string> appPath)
        {
            ToolStripMenuItem root = new ToolStripMenuItem("Экспорт IP и доменов");
            AddProgramExportItems(root.DropDownItems, appId, appPath);
            return root;
        }

        private void AddProgramExportItems(ToolStripItemCollection items, Func<int> appId, Func<string> appPath)
        {
            ToolStripMenuItem full = new ToolStripMenuItem("Полная таблица (IP, домен, трафик)…");
            ToolStripMenuItem ips = new ToolStripMenuItem("Только IP-адреса…");
            ToolStripMenuItem domains = new ToolStripMenuItem("Только домены…");
            ToolStripMenuItem custom = new ToolStripMenuItem("Свой формат (TXT/CSV, маска IP, поддомены)…");

            full.Click += delegate { ExportProgramData(appId(), appPath(), ProgramExportFull); };
            ips.Click += delegate { ExportProgramData(appId(), appPath(), ProgramExportIps); };
            domains.Click += delegate { ExportProgramData(appId(), appPath(), ProgramExportDomains); };
            custom.Click += delegate { ExportProgramData(appId(), appPath(), ProgramExportCustom); };

            items.Add(full);
            items.Add(ips);
            items.Add(domains);
            items.Add(new ToolStripSeparator());
            items.Add(custom);
        }

        private void AddProgramExportItems(ToolStripItemCollection items, int appId, string appPath)
        {
            AddProgramExportItems(items, delegate { return appId; }, delegate { return appPath; });
        }

        private ToolStripMenuItem CreateCategoryExportMenuItem(string category)
        {
            ToolStripMenuItem root = new ToolStripMenuItem("Экспорт IP и доменов типа «" + category + "»");
            AddCategoryExportItems(root.DropDownItems, category);
            return root;
        }

        private ToolStripMenuItem CreateCategoryExportMenuItem(Func<string> category)
        {
            ToolStripMenuItem root = new ToolStripMenuItem("Экспорт IP и доменов типа");
            AddCategoryExportItems(root.DropDownItems, category);
            return root;
        }

        private void AddCategoryExportItems(ToolStripItemCollection items, Func<string> category)
        {
            ToolStripMenuItem full = new ToolStripMenuItem("Полная таблица (IP, домен, трафик)…");
            ToolStripMenuItem ips = new ToolStripMenuItem("Только IP-адреса…");
            ToolStripMenuItem domains = new ToolStripMenuItem("Только домены…");
            ToolStripMenuItem custom = new ToolStripMenuItem("Свой формат (TXT/CSV, маска IP, поддомены)…");

            full.Click += delegate { ExportCategoryData(category(), ProgramExportFull); };
            ips.Click += delegate { ExportCategoryData(category(), ProgramExportIps); };
            domains.Click += delegate { ExportCategoryData(category(), ProgramExportDomains); };
            custom.Click += delegate { ExportCategoryData(category(), ProgramExportCustom); };

            items.Add(full);
            items.Add(ips);
            items.Add(domains);
            items.Add(new ToolStripSeparator());
            items.Add(custom);
        }

        private void AddCategoryExportItems(ToolStripItemCollection items, string category)
        {
            AddCategoryExportItems(items, delegate { return category; });
        }

        private void UpdateProgramExportButton()
        {
            if (_btnExportAppDomains == null) return;

            AppAggregate selected = _appsGrid != null ? _appsGrid.SelectedItem : null;
            bool hasProgram = (selected != null && selected.AppId > 0) || _appFilterId > 0;
            bool hasCategory = !string.IsNullOrEmpty(ResolveExportCategory(selected));
            bool idle = !_activeOperation && !_openingDatabase;
            _btnExportAppDomains.Enabled = idle && (hasProgram || hasCategory) && _currentTab == 2;
        }

        private CheckBox CreateExcludeLocalCheckBox()
        {
            CheckBox check = new CheckBox();
            check.Text = "Без локальных IP";
            check.Font = Theme.FontUiSmall;
            check.ForeColor = Theme.MutedDark;
            check.BackColor = Color.Transparent;
            check.AutoSize = false;
            check.Dock = DockStyle.Fill;
            check.Margin = new Padding(0, 5, 8, 5);
            check.TextAlign = ContentAlignment.MiddleLeft;
            check.Checked = _settings.ExportExcludeLocal;
            check.CheckedChanged += delegate
            {
                if (_suppressExcludeLocal) return;
                ApplyExcludeLocal(check.Checked);
            };

            _tips.SetToolTip(check,
                "Не выгружать локальные и служебные адреса:" + Environment.NewLine +
                "0.0.0.0, 127.0.0.1, 10.x, 172.16–31.x, 192.168.x, 169.254.x," + Environment.NewLine +
                "IPv6 local/ULA и неразобранные адреса.");
            return check;
        }

        private void ApplyExcludeLocal(bool value)
        {
            _settings.ExportExcludeLocal = value;
            SettingsStore.Save(_settings);

            _suppressExcludeLocal = true;
            try
            {
                if (_chkExcludeLocalApps != null) _chkExcludeLocalApps.Checked = value;
                if (_chkExcludeLocalDomains != null) _chkExcludeLocalDomains.Checked = value;
            }
            finally
            {
                _suppressExcludeLocal = false;
            }

            SetStatus(value
                ? "Локальные и служебные IP не выгружаются."
                : "Локальные и служебные IP будут выгружаться.");
        }

        private static List<DomainRow> FilterLocalRows(List<DomainRow> rows)
        {
            List<DomainRow> result = new List<DomainRow>(rows.Count);
            foreach (DomainRow row in rows)
            {
                if (!IpTools.IsLocalOrSpecial(row.Ip))
                    result.Add(row);
            }
            return result;
        }

        private async void ExportProgramData(int appId, string appPath, int mode)
        {
            if (_db == null || appId <= 0 || _activeOperation || _openingDatabase) return;

            string name = DisplayNames.FromPath(appPath);
            await ExportDomainData(
                "программы «" + name + "»",
                SafeFileNamePart(name),
                mode,
                delegate(NetLimiterDatabase db, long from, long to, int proto, CancellationToken token)
                {
                    return db.LoadDomains(from, to, proto, appId, token);
                });
        }

        private async void ExportCategoryData(string category, int mode)
        {
            if (_db == null || string.IsNullOrEmpty(category) || _activeOperation || _openingDatabase) return;

            List<int> appIds = new List<int>();
            HashSet<int> seen = new HashSet<int>();
            if (_appRows != null)
            {
                foreach (AppAggregate row in _appRows)
                {
                    if (row.AppId <= 0) continue;
                    if (!string.Equals(row.Category, category, StringComparison.OrdinalIgnoreCase)) continue;
                    if (seen.Add(row.AppId)) appIds.Add(row.AppId);
                }
            }

            if (appIds.Count == 0)
            {
                SetStatus("Для типа «" + category + "» нет программ за выбранный период.");
                MessageBox.Show(this,
                    "Для типа «" + category + "» за выбранный период не найдено программ." + Environment.NewLine + Environment.NewLine +
                    "Измените период, фильтр протокола или категорию.",
                    "Нет данных",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            await ExportDomainData(
                "типа «" + category + "»",
                SafeFileNamePart(category),
                mode,
                delegate(NetLimiterDatabase db, long from, long to, int proto, CancellationToken token)
                {
                    return db.LoadDomains(from, to, proto, appIds, token);
                });
        }

        private async Task ExportDomainData(
            string targetLabel,
            string fileBaseName,
            int mode,
            Func<NetLimiterDatabase, long, long, int, CancellationToken, List<DomainRow>> loader)
        {
            if (_db == null || _activeOperation || _openingDatabase) return;

            ProgramExportOptions customOptions = null;
            if (mode == ProgramExportCustom)
            {
                using (ProgramExportDialog customDialog = new ProgramExportDialog(_settings.ExportExcludeLocal))
                {
                    if (customDialog.ShowDialog(this) != DialogResult.OK) return;
                    customOptions = customDialog.Options;
                    if (customOptions.ExcludeLocalAddresses != _settings.ExportExcludeLocal)
                        ApplyExcludeLocal(customOptions.ExcludeLocalAddresses);
                }
            }

            string suffix;
            string title;
            switch (mode)
            {
                case ProgramExportIps:
                    suffix = "ips";
                    title = "Экспорт IP-адресов " + targetLabel;
                    break;
                case ProgramExportDomains:
                    suffix = "domains";
                    title = "Экспорт доменов " + targetLabel;
                    break;
                case ProgramExportCustom:
                    suffix = "custom";
                    title = "Свой формат вывода " + targetLabel;
                    break;
                default:
                    suffix = "ip-domains";
                    title = "Экспорт IP и доменов " + targetLabel;
                    break;
            }

            bool customTxt = customOptions != null && customOptions.TxtFormat;
            string extension = customTxt ? "txt" : "csv";
            string fileName = fileBaseName + "-" + suffix + "-" +
                DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + "." + extension;

            string path;
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = title;
                dialog.Filter = customTxt
                    ? "Текст (*.txt)|*.txt|Все файлы (*.*)|*.*"
                    : "CSV (разделитель ;)|*.csv|Все файлы (*.*)|*.*";
                dialog.DefaultExt = extension;
                dialog.AddExtension = true;
                dialog.FileName = fileName;

                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                path = dialog.FileName;
            }

            NetLimiterDatabase db = _db;
            long from = _fromMs;
            long to = _toMs;
            int proto = _protoFilter;
            CancellationTokenSource source = new CancellationTokenSource();
            _cts = source;
            CancellationToken token = source.Token;

            ShowBusy(mode == ProgramExportCustom ? "Свой формат вывода" : "Экспорт IP и доменов",
                "Чтение соединений " + targetLabel + "…", true);

            try
            {
                List<DomainRow> rows = await Task.Run(delegate
                {
                    return loader(db, from, to, proto, token);
                });

                if (_closing) return;
                token.ThrowIfCancellationRequested();

                int loadedCount = rows.Count;
                if (_settings.ExportExcludeLocal)
                    rows = FilterLocalRows(rows);

                if (rows.Count == 0)
                {
                    SetStatus("Нет данных для экспорта.");

                    if (loadedCount > 0)
                    {
                        MessageBox.Show(this,
                            "Для " + targetLabel + " найдены только локальные и служебные адреса " +
                            "(0.0.0.0, 127.0.0.1, 192.168.x.x и т. п.)." +
                            Environment.NewLine + Environment.NewLine +
                            "Снимите галочку «Без локальных IP», если их нужно выгрузить.",
                            "Нет данных",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                        return;
                    }

                    MessageBox.Show(this,
                        "Для " + targetLabel + " за выбранный период не найдено соединений." +
                        Environment.NewLine + Environment.NewLine +
                        "Увеличьте период или измените фильтр протокола.",
                        "Нет данных",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                if (mode == ProgramExportDomains)
                {
                    bool hasDomain = false;
                    foreach (DomainRow row in rows)
                    {
                        if (!string.IsNullOrEmpty(row.Domain))
                        {
                            hasDomain = true;
                            break;
                        }
                    }

                    if (!hasDomain)
                    {
                        SetStatus("Нет доменных имён для экспорта.");
                        MessageBox.Show(this,
                            "Для " + targetLabel + " за выбранный период не найдено доменных имён." +
                            Environment.NewLine + Environment.NewLine +
                            "Попробуйте экспорт «Только IP-адреса» или увеличьте период.",
                            "Нет доменов",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                        return;
                    }
                }

                string exportPath = path;
                int count = rows.Count;
                SetStatus("Запись файла…");

                if (mode == ProgramExportCustom)
                {
                    List<string> values = ProgramListExporter.Build(rows, customOptions);
                    if (values.Count == 0)
                    {
                        SetStatus("Нет данных для экспорта.");
                        MessageBox.Show(this,
                            "Для " + targetLabel + " с выбранными параметрами " +
                            "за этот период не найдено значений." + Environment.NewLine + Environment.NewLine +
                            "Измените период, фильтр протокола или настройки формата.",
                            "Нет данных",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                        return;
                    }

                    count = values.Count;
                    await Task.Run(delegate
                    {
                        ProgramListExporter.Write(values, exportPath, !customOptions.TxtFormat);
                    });
                }
                else if (mode == ProgramExportFull)
                {
                    await Task.Run(delegate
                    {
                        CsvExporter.ExportDomainRows(rows, exportPath);
                    });
                }
                else
                {
                    await Task.Run(delegate
                    {
                        count = CsvExporter.ExportDomainValues(rows, mode == ProgramExportDomains, exportPath);
                    });
                }

                SetStatus("Экспортировано: " + exportPath);

                string summary;
                if (mode == ProgramExportFull)
                    summary = "Строк в таблице: " + count.ToString("N0", CultureInfo.CurrentCulture);
                else if (mode == ProgramExportDomains)
                    summary = "Уникальных доменов: " + count.ToString("N0", CultureInfo.CurrentCulture);
                else if (mode == ProgramExportCustom)
                    summary = "Значений в файле: " + count.ToString("N0", CultureInfo.CurrentCulture);
                else
                    summary = "Уникальных IP-адресов: " + count.ToString("N0", CultureInfo.CurrentCulture);

                MessageBox.Show(this,
                    summary + "." + Environment.NewLine + exportPath,
                    "Готово",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (OperationCanceledException)
            {
                SetStatus("Экспорт отменён.");
            }
            catch (Exception ex)
            {
                Log.Error("Не удалось экспортировать IP и домены.", ex);
                SetStatus("Ошибка экспорта.");
                MessageBox.Show(this, ex.Message, "Ошибка экспорта", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (_cts == source) _cts = null;
                _activeOperation = false;
                HideBusy();
            }
        }

        private static string SafeFileNamePart(string value)
        {
            if (string.IsNullOrEmpty(value)) return "program";

            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool bad = c == ' ' || Array.IndexOf(invalid, c) >= 0;
                sb.Append(bad ? '_' : c);
            }

            string result = sb.ToString().Trim('_', '.', ' ');
            if (result.Length == 0) result = "program";
            if (result.Length > 48) result = result.Substring(0, 48);
            return result;
        }
    }
}
