using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NetLimiterParser
{
    internal sealed partial class MainForm
    {
        /// <summary>
        /// ПКМ по программе → «Программы-компаньоны (localhost)…».
        /// Ищет другие программы, которые общались с выбранной через 127.0.0.1/::1.
        /// </summary>
        private async void ShowLocalCompanions()
        {
            if (_db == null)
            {
                SetStatus("База NetLimiter не загружена.");
                return;
            }

            if (_appsGrid == null)
                return;

            AppAggregate source = _appsGrid.SelectedItem;
            if (source == null || source.AppId <= 0)
            {
                SetStatus("Выберите программу в таблице.");
                return;
            }

            if (_activeOperation || _openingDatabase)
                return;

            NetLimiterDatabase db = _db;
            long from = _fromMs;
            long to = _toMs;
            int proto = _protoFilter;
            int sourceId = source.AppId;
            string sourcePath = source.AppPath;
            string sourceCategory = source.Category;

            CancelActiveOperation();
            CancellationTokenSource searchSource = new CancellationTokenSource();
            _cts = searchSource;
            int version = ++_loadVersion;
            _activeOperation = true;

            ShowBusy("Программы-компаньоны", "Поиск связей через localhost…", true);

            try
            {
                List<CompanionRow> rows = await Task.Run(delegate
                {
                    return db.LoadLocalCompanions(from, to, sourceId, proto, searchSource.Token);
                });

                if (version != _loadVersion || _closing) return;

                _activeOperation = false;
                HideBusy();

                bool fallback = string.IsNullOrEmpty(sourceCategory) ||
                    string.Equals(sourceCategory, _classifier.Fallback.Name, StringComparison.OrdinalIgnoreCase);

                foreach (CompanionRow row in rows)
                {
                    row.AlreadyInCategory = !fallback && !string.IsNullOrEmpty(sourceCategory) &&
                        string.Equals(row.Category, sourceCategory, StringComparison.OrdinalIgnoreCase);
                    row.CanAddRule = !row.AlreadyInCategory &&
                        CompanionRulePattern(row.AppPath).Length > 0;
                }

                if (rows.Count == 0)
                {
                    MessageBox.Show(
                        this,
                        "За выбранный период не найдено других программ, которые общались с «" +
                        DisplayNames.FromPath(sourcePath) + "» через localhost (127.0.0.1 / ::1)." +
                        Environment.NewLine + Environment.NewLine +
                        "Связь находится, только если обе программы отслеживались NetLimiter." +
                        Environment.NewLine +
                        "Попробуйте увеличить период или изменить фильтр протокола.",
                        "Программы-компаньоны",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    SetStatus("Программы-компаньоны не найдены.");
                    return;
                }

                using (CompanionsDialog dialog = new CompanionsDialog(source, sourceCategory, rows, AddCompanionsToCategory))
                    dialog.ShowDialog(this);
            }
            catch (OperationCanceledException)
            {
                if (version == _loadVersion)
                    SetStatus("Поиск программ-компаньонов отменён.");
            }
            catch (Exception ex)
            {
                if (version == _loadVersion)
                {
                    Log.Error("Не удалось найти программы-компаньоны.", ex);
                    SetStatus("Ошибка поиска программ-компаньонов.");
                    MessageBox.Show(this, ex.Message, "Программы-компаньоны", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                if (_cts == searchSource) _cts = null;

                if (version == _loadVersion)
                {
                    _activeOperation = false;
                    HideBusy();
                }
            }
        }

        /// <summary>
        /// Добавляет правила «Процесс» для выбранных компаньонов в категорию
        /// исходной программы и сразу сохраняет categories.json.
        /// Возвращает null при успехе или текст ошибки.
        /// </summary>
        private string AddCompanionsToCategory(string categoryName, IList<CompanionRow> rows)
        {
            if (rows == null || rows.Count == 0)
                return "Не выбрано ни одной программы.";

            int index = FindCategoryIndex(categoryName);
            if (index < 0)
                return "Категория «" + (categoryName ?? "") + "» не найдена.";

            CategoryDef category = _categories[index];
            if (category.Rules == null) category.Rules = new List<CategoryRule>();

            bool wasDirty = _categoriesDirty;
            int added = 0;
            List<CategoryRule> addedRules = new List<CategoryRule>();
            StringBuilder names = new StringBuilder();

            foreach (CompanionRow row in rows)
            {
                if (row == null) continue;

                string pattern = CompanionRulePattern(row.AppPath);
                if (pattern.Length == 0) continue;
                if (HasProcessRule(category, pattern)) continue;

                string note = "Компаньон через localhost";
                if (!string.IsNullOrWhiteSpace(row.AppPath))
                    note += " · " + row.AppPath;

                CategoryRule rule = new CategoryRule("process", pattern, note);
                category.Rules.Add(rule);
                addedRules.Add(rule);
                added++;

                if (names.Length > 0) names.Append(", ");
                names.Append(DisplayNames.FromPath(row.AppPath));
            }

            if (added == 0)
                return "Для выбранных программ уже есть правила в категории «" + category.Name + "».";

            _categoriesDirty = true;
            if (!SaveCategories(true))
            {
                foreach (CategoryRule rule in addedRules)
                    category.Rules.Remove(rule);
                _categoriesDirty = wasDirty;
                return "Не удалось сохранить категории — изменения отменены.";
            }

            SetStatus("В категорию «" + category.Name + "» добавлены программы: " + names.ToString() + ".");
            return null;
        }

        private static string CompanionRulePattern(string appPath)
        {
            if (string.IsNullOrWhiteSpace(appPath)) return "";
            if (appPath.StartsWith("Приложение #", StringComparison.OrdinalIgnoreCase)) return "";

            string name = DisplayNames.FromPath(appPath).Trim();
            if (name.Length < 2) return "";
            return name;
        }

        private static bool HasProcessRule(CategoryDef category, string pattern)
        {
            if (category == null || category.Rules == null) return false;

            foreach (CategoryRule rule in category.Rules)
            {
                if (rule == null) continue;
                if (!string.Equals((rule.Type ?? "").Trim(), "process", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (string.Equals((rule.Pattern ?? "").Trim(), pattern, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }
}
