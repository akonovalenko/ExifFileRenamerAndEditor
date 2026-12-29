using ExifFileRenamer.Model;
using ExifImageRenamer;
using ExifImageRenamer.Forms;
using ExifImageRenamer.Model;
using ExifImageRenamer.Services;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ExifFileRenamer
{
    public partial class Form1 : Form
    {
        private const string EXIF_SAVE_ERROR_TITLE = "EXIF save error";
        private const string COLLAPSE_TOOLTIP = "Collapse this section";

        #region Private fields
        private ApplicationState appState;
        private FileNameTemplateBuilder _fileNameTemplate;
        private BackgroundWorker refreshBgWorker;
        private BackgroundWorker renameBgWorker;
        private BackgroundWorker analyzeBgWorker;
        private BackgroundWorker exifBatchBgWorker;
        private List<KeyValuePair<string, string>> _lastRenameBatch; // old full name → new full name
        private FileScanService _fileScanService;
        private BindingSource _filesBindingSource;
        private readonly RenameService _renameService = new RenameService();
        private int _renameTotalCount;
        private int _renameProcessedCount;
        private int _renameFailedCount;
        private string _currentPreviewFileName;
        private readonly ToolTip _toolTip = new ToolTip();
        private readonly Dictionary<GroupBox, int> _groupBoxExpandedHeights = new Dictionary<GroupBox, int>();
        private readonly Dictionary<GroupBox, Dictionary<Control, bool>> _groupBoxChildVisibility = new Dictionary<GroupBox, Dictionary<Control, bool>>();
        private readonly Dictionary<GroupBox, Button> _groupBoxToggleButtons = new Dictionary<GroupBox, Button>();
        #endregion

        #region Initialization

        public Form1()
        {
            this.InitializeComponent();
            this.InitializeUserComponents();
        }

        private void BuSelectAll_Click(object sender, EventArgs e)
        {
            if (appState.ImagesFiles == null) return;
            for (int i = 0; i < appState.ImagesFiles.Count; i++)
            {
                appState.ImagesFiles[i].Selected = true;
            }
            dataGridViewFiles.Refresh();
        }

        private void BuDeselectAll_Click(object sender, EventArgs e)
        {
            if (appState.ImagesFiles == null) return;
            for (int i = 0; i < appState.ImagesFiles.Count; i++)
            {
                appState.ImagesFiles[i].Selected = false;
            }
            dataGridViewFiles.Refresh();
        }

        private void InitializeUserComponents()
        {
            this._fileNameTemplate = new FileNameTemplateBuilder(
            chDateTimePrefix.Checked,
            chSuffixDelimiter.Checked,
            chCounter.Checked,
            chImageFilePrefix.Checked,
            chUseCameraName.Checked,
            chUseSoftwareName.Checked,
            chImageOrientation.Checked,
            chUseImageSize.Checked,
            edFilePrefix.Text,
            cbDateTimeStampFormat.Text,
            edSuffixDelimiter.Text,
            edCounterSuffix.Text,
            "MakeName",
                "ModelName",
                "Software",
                "Orientation",
                "100x100"
            );
            this._fileNameTemplate.PropertyChanged += FileNameTemplate_PropertyChanged;

            this._fileScanService = new FileScanService();
            this.appState = ApplicationState.GetInstance();

            this.FileNameTemplate_PropertyChanged(null, null);
            this.InitializeDataGrid();
            chHideWithoutExif.CheckedChanged += ChHideWithoutExif_CheckedChanged;
            ConfigureHideWithoutExifCheckBox();
            panelSelectButtons.SizeChanged += (s, e) => ConfigureHideWithoutExifCheckBox();
            // Capture child visibility after the form is shown. Before that, WinForms
            // reports Visible=false for controls whose parent form is not yet visible.
            this.Shown += (s, e) => InitializeCollapsibleGroupBoxes();
            dataGridViewFiles.CellDoubleClick += DataGridViewFiles_CellDoubleClick;
            pictureBox1.DoubleClick += PictureBox1_DoubleClick;

            // Tooltips
            _toolTip.SetToolTip(buRefresh, "Reload file list from the selected folder (Ctrl+R)");
            _toolTip.SetToolTip(buOpenPath, "Browse for images folder (Ctrl+O)");
            _toolTip.SetToolTip(buAnalyze, "Preview new file names based on current settings (F5)");
            _toolTip.SetToolTip(buRename, "Rename files according to preview (F9)");
            _toolTip.SetToolTip(buEditExif, "Edit EXIF fields of the selected image and save to file (Ctrl+E)");
            _toolTip.SetToolTip(buAddExif, "Add EXIF metadata to files that have none (date from file time, camera, artist...)");
            _toolTip.SetToolTip(buDeleteExif, "Remove ALL EXIF metadata from the selected files");

            // Button colors: Refresh = teal, Preview = blue, Rename = green
            buRefresh.FlatStyle = FlatStyle.Flat;
            // buRefresh.Image = CreateRefreshIcon(Color.White);
            buAnalyze.UseVisualStyleBackColor = false;
            buAnalyze.BackColor = Color.FromArgb(0, 120, 215);
            buAnalyze.ForeColor = Color.White;
            buRename.UseVisualStyleBackColor = false;
            buRename.BackColor = Color.FromArgb(16, 137, 62);
            buRename.ForeColor = Color.White;

            // Status bar: stretch state label to avoid truncation
            stlaState.Spring = true;

            // Info panel: alternating row colors
            lbFileInfo.DrawMode = DrawMode.OwnerDrawFixed;
            lbFileInfo.DrawItem += LbFileInfo_DrawItem;
        }

        private void InitializeCollapsibleGroupBoxes()
        {
            InitializeCollapsibleGroupBox(gbImagesDirectory);
            InitializeCollapsibleGroupBox(gbFileNamePattern);
            InitializeCollapsibleGroupBox(gbActions);
        }

        private void InitializeCollapsibleGroupBox(GroupBox groupBox)
        {
            if (groupBox == null) return;

            _groupBoxExpandedHeights[groupBox] = groupBox.Height;
            _groupBoxChildVisibility[groupBox] = groupBox.Controls
                .Cast<Control>()
                .ToDictionary(control => control, control => control.Visible);

            var toggle = new Button
            {
                Name = "buToggle" + groupBox.Name,
                Text = "▼",
                Width = 26,
                Height = 22,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                TabStop = true,
                AccessibleName = "Collapse " + groupBox.Text,
                Location = new Point(groupBox.ClientSize.Width - 32, 2),
                Margin = Padding.Empty
            };
            toggle.FlatAppearance.BorderSize = 0;
            toggle.Click += (s, e) => ToggleGroupBox(groupBox);
            groupBox.Controls.Add(toggle);
            toggle.BringToFront();
            _groupBoxToggleButtons[groupBox] = toggle;
            _toolTip.SetToolTip(toggle, COLLAPSE_TOOLTIP);

            groupBox.SizeChanged += (s, e) =>
            {
                if (toggle.IsDisposed) return;
                toggle.Location = new Point(groupBox.ClientSize.Width - toggle.Width - 5, 2);
            };
        }

        private void ToggleGroupBox(GroupBox groupBox)
        {
            if (groupBox == null || !_groupBoxToggleButtons.TryGetValue(groupBox, out var toggle)) return;

            bool collapse = groupBox.Height > 32;
            if (collapse)
            {
                foreach (Control control in groupBox.Controls)
                {
                    if (control != toggle) control.Visible = false;
                }
                groupBox.Height = 32;
                toggle.Text = "▶";
                toggle.AccessibleName = "Expand " + groupBox.Text;
                _toolTip.SetToolTip(toggle, "Expand this section");
            }
            else
            {
                groupBox.Height = _groupBoxExpandedHeights[groupBox];
                foreach (var item in _groupBoxChildVisibility[groupBox])
                {
                    if (!item.Key.IsDisposed) item.Key.Visible = item.Value;
                }
                toggle.Visible = true;
                toggle.Text = "▼";
                toggle.AccessibleName = "Collapse " + groupBox.Text;
                _toolTip.SetToolTip(toggle, COLLAPSE_TOOLTIP);
                toggle.BringToFront();
            }
        }

        #endregion

        #region Datagrid

        private void ConfigureHideWithoutExifCheckBox()
        {
            if (chHideWithoutExif == null || panelSelectButtons == null)
                return;

            // Keep the filter visible to the right of Select All / Deselect All,
            // including after DPI scaling and window resizing.
            chHideWithoutExif.Visible = true;
            chHideWithoutExif.AutoSize = false;
            chHideWithoutExif.Size = new Size(148, 28);
            chHideWithoutExif.Location = new Point(
                Math.Max(buDeselectAll.Right + 8,
                    panelSelectButtons.ClientSize.Width - chHideWithoutExif.Width - 8),
                Math.Max(0, (panelSelectButtons.ClientSize.Height - chHideWithoutExif.Height) / 2));
            chHideWithoutExif.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            chHideWithoutExif.BringToFront();
        }

        private void ChHideWithoutExif_CheckedChanged(object sender, EventArgs e)
        {
            ApplyFileListFilter();
        }

        private void ApplyFileListFilter()
        {
            if (appState?.ImagesFiles == null || dataGridViewFiles == null)
                return;

            // When enabled, show only files for which EXIF metadata was successfully detected.
            // This also hides unsupported/unknown formats (for example WEBP when the image
            // decoder cannot recognize it), as well as videos and images without EXIF.
            var files = chHideWithoutExif.Checked
                ? appState.ImagesFiles.Where(file => file.IsExifImage).ToList()
                : appState.ImagesFiles.ToList();

            if (_filesBindingSource == null)
                _filesBindingSource = new BindingSource();

            _filesBindingSource.DataSource = files;
            dataGridViewFiles.DataSource = _filesBindingSource;
            laImagesCount.Text = files.Count.ToString();
        }

        private void InitializeDataGrid()
        {
            dataGridViewFiles.AutoGenerateColumns = false;
            dataGridViewFiles.Columns.Clear();
            dataGridViewFiles.RowHeadersVisible = false;
            dataGridViewFiles.ColumnHeadersVisible = true;

            // Allow the user to resize columns. By default some columns used Fill autosizing
            // which can make widths feel fixed; disable automatic full-table autosizing so
            // the user can adjust column widths at runtime.
            dataGridViewFiles.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            dataGridViewFiles.AllowUserToResizeColumns = true;

            var colSelect = new DataGridViewCheckBoxColumn
            {
                DataPropertyName = "Selected",
                HeaderText = "",
                Name = "Select",
                Width = 28,
                ReadOnly = false
            };

            var colOldName = AddColumn("SourceFileName", "Old file name");
            colOldName.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            colOldName.Width = 140;
            colOldName.MinimumWidth = 120;
            colOldName.Resizable = DataGridViewTriState.True;

            var colNewName = AddColumn("TargetFileName", "New file name");
            colNewName.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            colNewName.Width = 140;
            colNewName.MinimumWidth = 120;
            colNewName.Resizable = DataGridViewTriState.True;

            var colDateTime = AddColumn("ImageDateTime", "Image DateTime");
            colDateTime.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            colDateTime.Width = 120;
            colDateTime.MinimumWidth = 120;
            colDateTime.Resizable = DataGridViewTriState.True;

            var colStatus = AddColumn("Status", "Status");
            colStatus.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            colStatus.Width = 120;
            colStatus.MinimumWidth = 80;
            colStatus.Resizable = DataGridViewTriState.True;

            dataGridViewFiles.Columns.Add(colSelect);
            dataGridViewFiles.Columns.Add(colOldName);
            dataGridViewFiles.Columns.Add(colNewName);
            dataGridViewFiles.Columns.Add(colDateTime);
            dataGridViewFiles.Columns.Add(colStatus);

            dataGridViewFiles.CellToolTipTextNeeded += DataGridViewFiles_CellToolTipTextNeeded;
            dataGridViewFiles.CellFormatting += DataGridViewFiles_CellFormatting;
            // Make checkbox clicks immediately commit the change so the underlying bound property updates
            dataGridViewFiles.EditMode = DataGridViewEditMode.EditOnEnter;
            dataGridViewFiles.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (dataGridViewFiles.CurrentCell is DataGridViewCheckBoxCell)
                    dataGridViewFiles.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
        }

        private void DataGridViewFiles_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            var fi = dataGridViewFiles.Rows[e.RowIndex].DataBoundItem as ProcessingFileInfo;
            if (fi == null || fi.IsExifImage)
                return;
            if (fi.IsBitmapImage)
            {
                // картинки без EXIF — светло-серый фон: кандидаты на Add EXIF
                e.CellStyle.BackColor = Color.FromArgb(235, 235, 235);
            }
            else
            {
                // не изображения (mp4 и т.п.) — бледно-красный фон: EXIF добавить нельзя
                e.CellStyle.BackColor = Color.FromArgb(252, 228, 228);
            }
        }

        DataGridViewTextBoxColumn AddColumn(string FieldName, string Caption)
        {
            return new DataGridViewTextBoxColumn
            {
                DataPropertyName = FieldName,
                HeaderText = Caption,
                Name = Caption,
                ReadOnly = true
            };
        }

        private void DataGridViewFiles_CellToolTipTextNeeded(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            if (e.RowIndex < 0) return;
            var fi = dataGridViewFiles.Rows[e.RowIndex].DataBoundItem as ProcessingFileInfo;
            if (fi == null) return;
            e.ToolTipText = fi.FullName + "\nStatus: " + fi.Status;
        }

        #endregion

        #region Form events
        private void BuClose_Click(object sender, EventArgs e)
        {
            Close();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            this.LoadSettings();
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            SaveSettings();
        }
        #endregion

        #region Settings
        private void SaveSettings()
        {
            var settings = new Settings
            {
                Width = Width,
                Height = Height,
                Top = Top,
                Left = Left,
                // prefer the path shown in the UI textbox (laPath) so manual edits are preserved
                SelectedPath = string.IsNullOrWhiteSpace(laPath.Text) || laPath.Text == "<< no selection >>" ? string.Empty : laPath.Text,
                FileTypesSelectedIndex = cbFileTypes.SelectedIndex
            };
            this.appState.SaveSettings(settings);
        }

        private void LoadSettings()
        {
            var settings = this.appState.Settings;
            if (settings != null)
            {
                Width = settings.Width;
                Height = settings.Height;
                Top = settings.Top;
                Left = settings.Left;
                folderBrowserDialog1.SelectedPath = settings.SelectedPath;
                laPath.Text = folderBrowserDialog1.SelectedPath;
                cbFileTypes.SelectedIndex = settings.FileTypesSelectedIndex >= 0
                    ? settings.FileTypesSelectedIndex
                    : 0;
            }
            else
            {
                cbFileTypes.SelectedIndex = 0; // default: *.*
            }
            this.cbFileTypes.SelectedIndexChanged += new System.EventHandler(this.CbFileTypes_SelectedIndexChanged);
        }
        #endregion

        #region Refresh worker

        private void RunRefreshWorker()
        {
            refreshBgWorker = new BackgroundWorker();
            refreshBgWorker.DoWork += new DoWorkEventHandler(RefreshBgWorker_DoWork);
            refreshBgWorker.RunWorkerCompleted += new RunWorkerCompletedEventHandler(RefreshBgWorker_RunWorkerCompleted);
            refreshBgWorker.ProgressChanged += new ProgressChangedEventHandler(UpdateProgressValue);
            refreshBgWorker.ProgressChanged += new ProgressChangedEventHandler(UpdateImagesCountLabel);
            refreshBgWorker.WorkerReportsProgress = true;
            refreshBgWorker.WorkerSupportsCancellation = true;
            refreshBgWorker.RunWorkerAsync();
        }

        private void BuOpenPath_Click(object sender, EventArgs e)
        {
            DialogResult result = folderBrowserDialog1.ShowDialog();
            if ((result == DialogResult.OK) || (result == DialogResult.Yes))
            {
                laPath.Text = folderBrowserDialog1.SelectedPath;
                // persist the selected path immediately so it becomes the "last browsed folder"
                try
                {
                    SaveSettings();
                }
                catch
                {
                    // ignore failures to save settings (do not block UI)
                }
                this.RunRefreshWorker();
            }
        }

        private void BuRefresh_Click(object sender, EventArgs e)
        {
            this.RunRefreshWorker();
        }

        void RefreshBgWorker_DoWork(object sender, DoWorkEventArgs e)
        {
            this.UpdateFileList();
        }

        void RefreshBgWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            this.WorkerCompleted((x) =>
            {
                refreshBgWorker.Dispose();
                this.StatisticsStopProcess();
            }, e);
        }

        #endregion

        #region File processing

        void UpdateFileList()
        {
            string selectedPath = null;
            string[] extensions = null;
            bool includeSubdirectories = false;

            Invoke(new Action(() =>
            {
                dataGridViewFiles.DataSource = null;
                appState.ImagesFiles.Clear();
                selectedPath = laPath.Text;
                extensions = FileScanService.NormalizeExtensions(cbFileTypes.Text);
                includeSubdirectories = chIncludeSubdirectories.Checked;
            }));

            var watch = System.Diagnostics.Stopwatch.StartNew();
            var results = _fileScanService.Scan(
                selectedPath,
                extensions,
                includeSubdirectories,
                () => refreshBgWorker.CancellationPending,
                count => Invoke(new Action(() => StatisticsStartProcess(count, $"Start processing {count} images"))),
                (count, total) => refreshBgWorker.ReportProgress(total > 0 ? count * 100 / total : 0, $"{count}/{total}"));

            foreach (var fileInfo in results)
                appState.ImagesFiles.Add(fileInfo);

            watch.Stop();
            var elapsedSec = watch.Elapsed.TotalSeconds;

            Invoke(new Action(() =>
            {
                _filesBindingSource = new BindingSource();
                ApplyFileListFilter();
                if (dataGridViewFiles.Columns.Contains("Select"))
                {
                    var col = dataGridViewFiles.Columns["Select"] as DataGridViewCheckBoxColumn;
                    if (col != null) col.ReadOnly = false;
                }
                laImagesCount.Text = dataGridViewFiles.Rows.Count.ToString();
                stlaState.Text = $"{appState.ImagesFiles.Count} files processed in {elapsedSec:0.##} seconds.";
            }));
        }

        #endregion

        #region Picture preview

        private void ShowPicture(string fileName)
        {
            _currentPreviewFileName = fileName;
            var oldImage = pictureBox1.Image;
            pictureBox1.Image = null;
            oldImage?.Dispose();

            var bytes = File.ReadAllBytes(fileName);
            using (var ms = new MemoryStream(bytes))
            using (var img = Image.FromStream(ms))
            {
                var bmp = new Bitmap(img);
                ImageOrientationService.ApplyExifOrientation(bmp);
                pictureBox1.Image = bmp;
            }
        }

        private void DataGridViewFiles_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= dataGridViewFiles.Rows.Count) return;
            if (dataGridViewFiles.Rows[e.RowIndex].DataBoundItem is ProcessingFileInfo file)
                ShowImagePreviewDialog(file.FullName);
        }

        private void PictureBox1_DoubleClick(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(_currentPreviewFileName) && File.Exists(_currentPreviewFileName))
                ShowImagePreviewDialog(_currentPreviewFileName);
        }

        private void ShowImagePreviewDialog(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName) || !File.Exists(fileName)) return;
            try
            {
                // Use the currently displayed grid order so Prev/Next follows sorting and filtering.
                var imageFiles = new List<string>();
                foreach (DataGridViewRow row in dataGridViewFiles.Rows)
                {
                    var item = row.DataBoundItem as ProcessingFileInfo;
                    if (item != null && (item.IsBitmapImage || item.IsExifImage) && File.Exists(item.FullName))
                        imageFiles.Add(item.FullName);
                }

                if (imageFiles.Count == 0)
                    imageFiles.Add(fileName);

                var currentIndex = imageFiles.FindIndex(path =>
                    string.Equals(path, fileName, StringComparison.OrdinalIgnoreCase));
                if (currentIndex < 0)
                {
                    imageFiles.Add(fileName);
                    currentIndex = imageFiles.Count - 1;
                }

                using (var dialog = new ImagePreviewForm(
                    imageFiles,
                    currentIndex,
                    PreviewFileHasExif,
                    PerformPreviewExifAction))
                {
                    dialog.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Unable to display image: {ex.Message}", "Image Preview",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private bool PreviewFileHasExif(string fileName)
        {
            var info = appState?.ImagesFiles?.FirstOrDefault(item =>
                string.Equals(item.FullName, fileName, StringComparison.OrdinalIgnoreCase));
            return info != null ? info.IsExifImage :
                _fileScanService.CreateFileInfo(new FileInfo(fileName)).IsExifImage;
        }

        private bool PerformPreviewExifAction(string fileName, PreviewExifAction action)
        {
            if (string.IsNullOrWhiteSpace(fileName) || !File.Exists(fileName))
                return false;

            var fi = appState?.ImagesFiles?.FirstOrDefault(item =>
                string.Equals(item.FullName, fileName, StringComparison.OrdinalIgnoreCase));
            if (fi == null)
                fi = CreateFileInfo(new FileInfo(fileName));

            var writer = new ExifWriterService();
            switch (action)
            {
                case PreviewExifAction.Edit:
                    if (!fi.IsExifImage) return false;
                    using (var editForm = new ExifEditForm(fi.SourceFileName, fi.Exif))
                    {
                        if (editForm.ShowDialog(this) != DialogResult.OK) return false;
                        if (!writer.TrySaveExifInfo(fileName, editForm.GetValues(), out string editError))
                        {
                            MessageBox.Show(this, editError, EXIF_SAVE_ERROR_TITLE, MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return false;
                        }
                    }
                    break;

                case PreviewExifAction.Add:
                    if (fi.IsExifImage || !fi.IsBitmapImage) return false;
                    using (var addForm = new AddExifForm(1))
                    {
                        if (addForm.ShowDialog(this) != DialogResult.OK) return false;
                        var values = addForm.GetRequest().CreateValuesFor(new FileInfo(fileName));
                        if (!writer.TrySaveExifInfo(fileName, values, out string addError))
                        {
                            MessageBox.Show(this, addError, EXIF_SAVE_ERROR_TITLE, MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return false;
                        }
                    }
                    break;

                case PreviewExifAction.Delete:
                    if (!fi.IsExifImage) return false;
                    if (MessageBox.Show(this, "Remove ALL EXIF metadata from this image?\nThis cannot be undone.",
                        "Delete EXIF", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                        return false;
                    if (!writer.TryRemoveExifInfo(fileName, out string deleteError))
                    {
                        MessageBox.Show(this, deleteError, "EXIF removal error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return false;
                    }
                    break;

                default:
                    return false;
            }

            ReloadFileInfo(fi);
            return true;
        }

        // Показываем все поля EXIF при чтении, в том числе пустые.
        private void AddInfo(string caption, string value)
        {
            lbFileInfo.Items.Add(caption + " - " + value);
        }

        private void DataGridView1_SelectionChanged(object sender, EventArgs e)
        {
            buEditExif.Enabled = false;
            buAddExif.Enabled = false;
            buDeleteExif.Enabled = false;
            editExifToolStripMenuItem.Enabled = false;
            if ((dataGridViewFiles.RowCount < 1) || (dataGridViewFiles.SelectedRows.Count < 1)) return;
            ProcessingFileInfo fi = (ProcessingFileInfo)dataGridViewFiles.SelectedRows[0].DataBoundItem;
            buEditExif.Enabled = fi.IsExifImage;                       // редактирование — только где EXIF есть
            buDeleteExif.Enabled = fi.IsExifImage;
            buAddExif.Enabled = !fi.IsExifImage && fi.IsBitmapImage;   // добавление — только где EXIF нет
            editExifToolStripMenuItem.Enabled = buEditExif.Enabled;
            try
            {
                lbFileInfo.Items.Clear();

                lbFileInfo.Items.Add("Size, byte - " + fi.SizeInBytes);
                if (fi.IsExifImage)
                {
                    var exif = fi.Exif;
                    lbFileInfo.Items.Add("File create date time - " + fi.CreatedOn);
                    lbFileInfo.Items.Add("---   EXIF Info   ---");
                    // показываем все поля EXIF, включая пустые
                    bool hasDate = exif.OriginalDateTime != default(DateTime);
                    AddInfo("Date", hasDate ? exif.OriginalDateTime.ToShortDateString() : string.Empty);
                    AddInfo("Time", hasDate ? exif.OriginalDateTime.ToLongTimeString() : string.Empty);
                    AddInfo("Description", exif.Description);
                    AddInfo("Make", exif.MakeName);
                    AddInfo("Model", exif.ModelName);
                    AddInfo("Software", exif.Software);
                    AddInfo("Image size (X:Y)", exif.Width + " : " + exif.Height);
                    AddInfo("ResolutionUnit", exif.ResolutionUnit);
                    AddInfo("Resolution (X:Y)", exif.XResolution + " : " + exif.YResolution);
                    AddInfo("Orientation", exif.Orientation);
                    AddInfo("Exif Version", exif.ExifVersion);
                    AddInfo("Focal Length", exif.FocalLength);
                    AddInfo("Exposure", exif.ExposureTime);
                    AddInfo("Aperture", exif.FNumber);
                    AddInfo("ISO", exif.ISOSpeed);
                    AddInfo("Flash", exif.Flash);
                    AddInfo("Exposure program", exif.ExposureProgram);
                    AddInfo("Metering mode", exif.MeteringMode);
                    AddInfo("Exposure bias", exif.ExposureBias);
                    AddInfo("White balance", exif.WhiteBalance);
                    AddInfo("Exposure mode", exif.ExposureMode);
                    AddInfo("Focal (35mm eq.)", exif.FocalLengthIn35mm);
                    AddInfo("Scene type", exif.SceneCaptureType);
                    AddInfo("Color space", exif.ColorSpace);
                    AddInfo("GPS", string.IsNullOrEmpty(exif.GpsLatitude) ? string.Empty : exif.GpsLatitude + ", " + exif.GpsLongitude);
                    AddInfo("Artist", exif.Artist);
                    AddInfo("Copyright", exif.Copyright);
                }
                else if (fi.IsBitmapImage)
                {
                    lbFileInfo.Items.Add("File create date time - " + fi.Bitmap.OriginalDateTime);
                    lbFileInfo.Items.Add("Image size (X:Y) " + fi.Bitmap.Width + " : " + fi.Bitmap.Height);
                    lbFileInfo.Items.Add("Resolution dpi (V:H) " + fi.Bitmap.VerticalResolution + " : " + fi.Bitmap.HorizontalResolution);
                    lbFileInfo.Items.Add("Pixel format - " + fi.Bitmap.PixelFormat);
                }
                else
                {
                    lbFileInfo.Items.Add("File with extension [" + fi.Extension + "] not recognized as image");
                }

                if (fi.IsBitmapImage || fi.IsExifImage)
                {
                    this.ShowPicture(fi.FullName);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Image Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        #endregion

        //private static Bitmap CreateRefreshIcon(Color color)
        //{
        //    var bmp = new Bitmap(16, 16, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        //    using (var g = Graphics.FromImage(bmp))
        //    {
        //        g.Clear(Color.Transparent);
        //        g.SmoothingMode = SmoothingMode.AntiAlias;
        //        using (var pen = new Pen(color, 2.0f))
        //        {
        //            pen.CustomEndCap = new AdjustableArrowCap(3f, 3f, true);
        //            g.DrawArc(pen, 1, 1, 14, 14, 100f, 300f);
        //        }
        //    }
        //    return bmp;
        //}

        #region EXIF editing

        private void BuEditExif_Click(object sender, EventArgs e)
        {
            if (dataGridViewFiles.SelectedRows.Count < 1) return;
            var fi = dataGridViewFiles.SelectedRows[0].DataBoundItem as ProcessingFileInfo;
            if (fi == null || !fi.IsExifImage) return;

            using (var editForm = new ExifEditForm(fi.SourceFileName, fi.Exif))
            {
                if (editForm.ShowDialog(this) != DialogResult.OK)
                    return;

                var writer = new ExifWriterService();
                if (!writer.TrySaveExifInfo(fi.FullName, editForm.GetValues(), out string errors))
                {
                    MessageBox.Show(errors, EXIF_SAVE_ERROR_TITLE, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                this.ReloadFileInfo(fi);
            }
        }

        private void ReloadFileInfo(IProcessingFileInfo fi)
        {
            var index = appState.ImagesFiles.IndexOf(fi);
            if (index < 0) return;

            var updated = this.CreateFileInfo(new FileInfo(fi.FullName));
            appState.ImagesFiles[index] = updated;
            // Rebind the filtered view so changes to IsExifImage are reflected immediately.
            ApplyFileListFilter();
            foreach (DataGridViewRow row in dataGridViewFiles.Rows)
            {
                var item = row.DataBoundItem as ProcessingFileInfo;
                if (item != null && string.Equals(item.FullName, updated.FullName, StringComparison.OrdinalIgnoreCase))
                {
                    row.Selected = true;
                    if (row.Cells.Count > 0)
                        dataGridViewFiles.CurrentCell = row.Cells[0];
                    break;
                }
            }
            this.DataGridView1_SelectionChanged(dataGridViewFiles, EventArgs.Empty);
            stlaState.Text = string.Format("EXIF updated: {0}", updated.SourceFileName);
        }

        /// <summary>
        /// Extracts file metadata consistently for initial loading and after file updates.
        /// A failed EXIF read is not treated as proof that the file has no EXIF.
        /// </summary>
        private ProcessingFileInfo CreateFileInfo(FileInfo fileInfo)
        {
            return _fileScanService.CreateFileInfo(fileInfo);
        }


        #endregion

        #region Info panel draw

        private void LbFileInfo_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            var backColor = selected
                ? SystemColors.Highlight
                : (e.Index % 2 == 0 ? Color.White : Color.FromArgb(235, 240, 250));
            var textColor = selected ? SystemColors.HighlightText : SystemColors.ControlText;
            using (var brush = new SolidBrush(backColor))
                e.Graphics.FillRectangle(brush, e.Bounds);
            using (var brush = new SolidBrush(textColor))
                e.Graphics.DrawString(lbFileInfo.Items[e.Index].ToString(), e.Font, brush,
                    e.Bounds.X + 2f, e.Bounds.Y + 1f);
            e.DrawFocusRectangle();
        }

        #endregion

        #region Analyze worker

        private void BuAnalyze_Click(object sender, EventArgs e)
        {
            if (appState.ImagesFiles == null || appState.ImagesFiles.Count < 1)
            {
                MessageBox.Show("Error! List of source files is empty!\nPlease,click [...] button for select folder with images!");
                return;
            }

            // ensure there are selected items to analyze
            int selectedCount = 0;
            foreach (ProcessingFileInfo fi in appState.ImagesFiles)
                if (fi.Selected) selectedCount++;
            if (selectedCount == 0)
            {
                MessageBox.Show(this, "No files selected for preview. Please select files to analyze.", "Preview", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            analyzeBgWorker = new BackgroundWorker();
            analyzeBgWorker.DoWork += new DoWorkEventHandler(AnalyzeImages_BgWorker_DoWork);
            analyzeBgWorker.RunWorkerCompleted += new RunWorkerCompletedEventHandler(BgWorker_RunWorkerCompleted);
            analyzeBgWorker.ProgressChanged += new ProgressChangedEventHandler(UpdateProgressValue);
            analyzeBgWorker.WorkerReportsProgress = true;
            analyzeBgWorker.WorkerSupportsCancellation = true;
            analyzeBgWorker.RunWorkerAsync();
        }

        private void AnalyzeImages_BgWorker_DoWork(object sender, DoWorkEventArgs e)
        {
            this.AnalyzeImages();
        }

        private void BgWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            this.WorkerCompleted((x) =>
            {
                dataGridViewFiles.Refresh();
                analyzeBgWorker.Dispose();
                this.StatisticsStopProcess();
            }, e);
        }

        private void AnalyzeImages()
        {
            if (appState.ImagesFiles == null)
                return;

            var watch = System.Diagnostics.Stopwatch.StartNew();
            Invoke(new Action(() => stlaState.Text = "Preparing preview."));

            // build list of selected items to analyze (do not change UI order)
            bool skipUnprocessed = false;
            Invoke(new Action(() => skipUnprocessed = chSkipUnprocessed.Checked));

            var selectedItems = new List<ProcessingFileInfo>();
            for (int i = 0; i < appState.ImagesFiles.Count; i++)
            {
                var fi = (ProcessingFileInfo)appState.ImagesFiles[i];
                if (!fi.Selected)
                    continue;
                if (!fi.IsExifImage && skipUnprocessed)
                    continue;
                selectedItems.Add(fi);
            }

            int totalCount = selectedItems.Count;
            if (totalCount == 0)
            {
                watch.Stop();
                Invoke(new Action(() => stlaState.Text = "Nothing to analyze (no selected items)."));
                return;
            }

            // Create a sorted copy for determining sequence numbers, but do not modify appState.ImagesFiles order
            var orderedForNumbering = selectedItems.ToList();
            orderedForNumbering.Sort();

            Invoke(new Action(() => this.StatisticsStartProcess(totalCount, "Analyzing selected images info.")));

            var fileNameFactory = new FileNameFactory();
            for (int i = 0; i < orderedForNumbering.Count; i++)
            {
                // Apply naming based on sorted sequence but this does not change grid order
                fileNameFactory.Create(this._fileNameTemplate, orderedForNumbering[i], i + 1);
                analyzeBgWorker.ReportProgress(totalCount > 0 ? i * 100 / totalCount : 0);

                if (analyzeBgWorker.CancellationPending)
                    break;
            }

            watch.Stop();
            var elapsedSec = watch.Elapsed.TotalSeconds;
            Invoke(new Action(() => stlaState.Text = $"{totalCount} selected files processed in {elapsedSec:0.##} seconds."));
        }

        #endregion

        #region Rename worker

        private void BuRename_Click(object sender, EventArgs e)
        {
            // compute number of files that will be renamed and initialize progress
            int totalToRename = 0;
            bool skipUnprocessedLocal = chSkipUnprocessed.Checked;
            foreach (ProcessingFileInfo fi in appState.ImagesFiles)
            {
                // only consider user-selected items for renaming
                if (!fi.Selected)
                    continue;
                if ((!fi.IsExifImage && skipUnprocessedLocal) || fi.Status == Constants.NO_CHANGES)
                    continue;
                totalToRename++;
            }
            _renameTotalCount = totalToRename;
            if (_renameTotalCount == 0)
            {
                MessageBox.Show(this, "No files selected for renaming.", "Rename", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var renameCandidates = appState.ImagesFiles
                .Where(fi => fi.Selected
                    && !(skipUnprocessedLocal && !fi.IsExifImage)
                    && fi.Status != Constants.NO_CHANGES);
            var conflicts = RenameBatchValidator.FindConflicts(renameCandidates);

            if (conflicts.Count > 0)
            {
                var message = "Rename was not started because of file name conflicts:\n\n"
                    + string.Join(Environment.NewLine, conflicts.Take(10));
                if (conflicts.Count > 10)
                    message += string.Format("\n... and {0} more.", conflicts.Count - 10);

                MessageBox.Show(this, message, "Rename conflicts", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // ask user to confirm only after the batch has passed validation
            var confirm = MessageBox.Show(this,
                string.Format("Rename {0} selected file(s)?", _renameTotalCount),
                "Confirm Rename", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes)
                return;

            _renameProcessedCount = 0;
            _renameFailedCount = 0;
            this.StatisticsStartProcess(totalToRename, "Renaming files...");

            renameBgWorker = new BackgroundWorker();
            renameBgWorker.DoWork += new DoWorkEventHandler(RenameWorkerDoWork);
            renameBgWorker.RunWorkerCompleted += new RunWorkerCompletedEventHandler(RenameWorkerCompleted);
            renameBgWorker.ProgressChanged += new ProgressChangedEventHandler(UpdateProgressValue);
            renameBgWorker.WorkerReportsProgress = true;
            renameBgWorker.WorkerSupportsCancellation = true;
            renameBgWorker.RunWorkerAsync();
        }

        private void RenameFiles(DoWorkEventArgs e)
        {
            bool skipUnprocessed = false;
            Invoke(new Action(() => skipUnprocessed = chSkipUnprocessed.Checked));

            var candidates = appState.ImagesFiles
                .Where(fi => fi.Selected
                    && !(skipUnprocessed && !fi.IsExifImage)
                    && fi.Status != Constants.NO_CHANGES);

            var result = _renameService.Rename(
                candidates,
                () => renameBgWorker.CancellationPending,
                (completed, total) => renameBgWorker.ReportProgress(total > 0 ? completed * 100 / total : 100,
                    string.Format("{0}/{1}", completed, total)));

            _lastRenameBatch = result.Journal.Count > 0 ? result.Journal : null;
            _renameProcessedCount = result.RenamedCount;
            _renameFailedCount = result.FailedCount;
            e.Cancel = result.Canceled;
        }

        void RenameWorkerDoWork(object sender, DoWorkEventArgs e)
        {
            RenameFiles(e);
        }

        void RenameWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            undoRenameToolStripMenuItem.Enabled = _lastRenameBatch != null && _lastRenameBatch.Count > 0;

            dataGridViewFiles.Refresh();
            this.DataGridView1_SelectionChanged(dataGridViewFiles, EventArgs.Empty);

            if (e.Error != null)
            {
                MessageBox.Show(e.Error.Message);
            }
            else if (e.Cancelled)
            {
                stlaState.Text = string.Format("Rename canceled: {0} of {1} file(s) renamed.",
                    _renameProcessedCount, _renameTotalCount);
            }
            else
            {
                stlaState.Text = string.Format("Rename: {0} of {1} file(s) renamed.",
                    _renameProcessedCount, _renameTotalCount);
                if (_renameFailedCount > 0)
                {
                    MessageBox.Show(this,
                        string.Format("{0} of {1} file(s) could not be renamed. See the Status column.",
                            _renameFailedCount, _renameTotalCount),
                        "Rename", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            renameBgWorker.Dispose();
            this.StatisticsStopProcess();
        }

        private void UndoRenameToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var batch = _lastRenameBatch;
            if (batch == null || batch.Count == 0)
                return;

            if (MessageBox.Show(this,
                string.Format("Restore the original names of {0} renamed file(s)?", batch.Count),
                "Undo Last Rename", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            int restored = this._renameService.Undo(batch.AsEnumerable().Reverse());

            _lastRenameBatch = null;
            undoRenameToolStripMenuItem.Enabled = false;
            stlaState.Text = string.Format("Undo: restored {0} of {1} file name(s).", restored, batch.Count);
            if (restored < batch.Count)
                MessageBox.Show(this,
                    string.Format("{0} file(s) could not be restored (moved, renamed again or locked).", batch.Count - restored),
                    "Undo Last Rename", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            BuRefresh_Click(sender, e);
        }

        #endregion

        #region EXIF batch operations (shift dates, remove EXIF)

        private void ShiftDatesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var all = this.GetFilesWithExifDate(false);
            if (all.Count == 0)
            {
                MessageBox.Show(this, "There are no files with an EXIF date in the list.\nLoad a folder first (Ctrl+R).",
                    "Shift EXIF Dates", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var selected = this.GetFilesWithExifDate(true);
            var sample = (selected.Count > 0 ? selected : all)[0].Exif.OriginalDateTime;

            using (var shiftForm = new TimeShiftForm(all.Count, selected.Count, sample))
            {
                if (shiftForm.ShowDialog(this) != DialogResult.OK)
                    return;

                var targets = shiftForm.SelectedOnly ? selected : all;
                var offset = shiftForm.Offset;
                var writer = new ExifWriterService();
                this.RunExifBatchWorker(targets, fi =>
                {
                    var values = new ExifEditValues { OriginalDateTime = fi.Exif.OriginalDateTime + offset };
                    return writer.TrySaveExifInfo(fi.FullName, values, out string error) ? null : error;
                }, "Shifting EXIF dates");
            }
        }

        private void RemoveExifToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var targets = this.GetFilesWithExif(true);
            if (targets.Count == 0)
            {
                MessageBox.Show(this, "Select the files to clean in the list first\n(Ctrl+A selects all; only files with EXIF are processed).",
                    "Remove EXIF", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show(this,
                string.Format("Remove ALL EXIF metadata from {0} selected file(s)?\nThis cannot be undone.", targets.Count),
                "Remove EXIF", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            var writer = new ExifWriterService();
            this.RunExifBatchWorker(targets, fi =>
                writer.TryRemoveExifInfo(fi.FullName, out string error) ? null : error,
                "Removing EXIF metadata");
        }

        private void AddExifToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var targets = this.GetFilesWithoutExif(true);
            if (targets.Count == 0)
            {
                MessageBox.Show(this, "Select the files without EXIF metadata in the list first.\nFiles that already have EXIF are not affected by this operation.",
                    "Add EXIF to Files", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var addForm = new AddExifForm(targets.Count))
            {
                if (addForm.ShowDialog(this) != DialogResult.OK)
                    return;

                var request = addForm.GetRequest();   // snapshot: живёт дольше формы
                var writer = new ExifWriterService();
                this.RunExifBatchWorker(targets, fi =>
                {
                    var values = request.CreateValuesFor(new FileInfo(fi.FullName));
                    return writer.TrySaveExifInfo(fi.FullName, values, out string error) ? null : error;
                }, "Adding EXIF metadata");
            }
        }

        private List<IProcessingFileInfo> GetFilesWithoutExif(bool selectedOnly)
        {
            var result = new List<IProcessingFileInfo>();
            if (selectedOnly)
            {
                foreach (DataGridViewRow row in dataGridViewFiles.SelectedRows)
                {
                    var fi = row.DataBoundItem as IProcessingFileInfo;
                    if (fi != null && !fi.IsExifImage && fi.IsBitmapImage)
                        result.Add(fi);
                }
                result.Reverse();
            }
            else if (appState.ImagesFiles != null)
            {
                foreach (var item in appState.ImagesFiles)
                {
                    if (!item.IsExifImage && item.IsBitmapImage)
                        result.Add(item);
                }
            }
            return result;
        }

        private List<IProcessingFileInfo> GetFilesWithExif(bool selectedOnly)
        {
            var result = new List<IProcessingFileInfo>();
            if (selectedOnly)
            {
                foreach (DataGridViewRow row in dataGridViewFiles.SelectedRows)
                {
                    var fi = row.DataBoundItem as IProcessingFileInfo;
                    if (fi != null && fi.IsExifImage)
                        result.Add(fi);
                }
                result.Reverse(); // SelectedRows enumerates in reverse order
            }
            else if (appState.ImagesFiles != null)
            {
                foreach (var item in appState.ImagesFiles)
                {
                    if (item.IsExifImage)
                        result.Add(item);
                }
            }
            return result;
        }

        private List<IProcessingFileInfo> GetFilesWithExifDate(bool selectedOnly)
        {
            var result = this.GetFilesWithExif(selectedOnly);
            result.RemoveAll(fi => fi.Exif == null || fi.Exif.OriginalDateTime == default(DateTime));
            return result;
        }

        /// <summary>
        /// Runs an EXIF batch operation asynchronously for the specified files and updates their status.
        /// </summary>
        /// <param name="targets">The files to process.</param>
        /// <param name="operation">The operation to apply to each file.</param>
        /// <param name="operationName">The display name of the operation.</param>
        private void RunExifBatchWorker(IList<IProcessingFileInfo> targets, Func<IProcessingFileInfo, string> operation, string operationName)
        {
            var worker = new BackgroundWorker { WorkerReportsProgress = true, WorkerSupportsCancellation = true };
            exifBatchBgWorker = worker;
            worker.ProgressChanged += UpdateProgressValue;

            worker.DoWork += (s, e) =>
            {
                int failed = 0;
                for (int i = 0; i < targets.Count; i++)
                {
                    if (worker.CancellationPending)
                    {
                        e.Cancel = true;
                        break;
                    }
                    var target = targets[i];
                    var error = operation(target);
                    if (error != null)
                    {
                        failed++;
                        target.SetStatus(error);
                    }
                    else
                    {
                        // перечитываем только изменённый файл (в фоне) и подменяем его в списке
                        var updated = this.CreateFileInfo(new FileInfo(target.FullName));
                        updated.Selected = target.Selected;
                        updated.SetDefaultStatus();
                        Invoke(new Action(() =>
                        {
                            var index = appState.ImagesFiles.IndexOf(target);
                            if (index >= 0)
                            {
                                appState.ImagesFiles[index] = updated;
                                dataGridViewFiles.Refresh();
                            }
                        }));
                    }
                    worker.ReportProgress((i + 1) * 100 / targets.Count);
                }
                if (!e.Cancel)
                    e.Result = failed;
            };

            worker.RunWorkerCompleted += (s, e) =>
            {
                this.StatisticsStopProcess();
                exifBatchBgWorker = null;
                worker.Dispose();

                dataGridViewFiles.Refresh();
                this.DataGridView1_SelectionChanged(dataGridViewFiles, EventArgs.Empty);

                if (e.Error != null)
                {
                    MessageBox.Show(e.Error.Message);
                }
                else if (e.Cancelled)
                {
                    stlaState.Text = string.Format("{0}: canceled.", operationName);
                }
                else if (e.Result is int failed && failed > 0)
                {
                    stlaState.Text = string.Format("{0}: {1} of {2} file(s) failed.", operationName, failed, targets.Count);
                    MessageBox.Show(this,
                        string.Format("{0} of {1} file(s) failed — see the Status column.", failed, targets.Count),
                        operationName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                else
                {
                    stlaState.Text = string.Format("{0}: {1} file(s) updated.", operationName, targets.Count);
                }
            };

            this.StatisticsStartProcess(100, operationName + "...");
            worker.RunWorkerAsync();
        }

        #endregion

        #region Workers common actions

        private void WorkerCompleted(Action<RunWorkerCompletedEventArgs> action, RunWorkerCompletedEventArgs e)
        {
            if (e.Error != null)
                MessageBox.Show(e.Error.Message);
            else if (e.Cancelled)
                MessageBox.Show("Canceled");
            action.Invoke(e);
        }

        void UpdateProgressValue(object sender, ProgressChangedEventArgs e)
        {
            // Support workers that report percentage (0-100) while pbTotal.Maximum may be a total count.
            // If maximum is greater than 100, treat ProgressPercentage as percent and scale to maximum.
            try
            {
                if (pbTotal.Maximum > 100)
                {
                    // If UserState contains a "count/total" string, prefer the explicit count
                    if (e.UserState is string s && s.Contains("/"))
                    {
                        var parts = s.Split('/');
                        if (int.TryParse(parts[0], out int count))
                        {
                            pbTotal.Value = Math.Min(count, pbTotal.Maximum);
                            return;
                        }
                    }

                    // Otherwise interpret ProgressPercentage as percent (0-100) and map to absolute value
                    var scaled = (int)((long)e.ProgressPercentage * pbTotal.Maximum / 100L);
                    pbTotal.Value = Math.Min(Math.Max(scaled, 0), pbTotal.Maximum);
                }
                else
                {
                    pbTotal.Value = Math.Min(e.ProgressPercentage, pbTotal.Maximum);
                }
            }
            catch
            {
                // ignore invalid progress values
            }
        }

        void UpdateImagesCountLabel(object sender, ProgressChangedEventArgs e)
        {
            if (e.UserState != null)
                laImagesCount.Text = e.UserState.ToString();
        }

        public void StatisticsStartProcess(int max, string message)
        {
            buCancelProcess.Enabled = true;
            pbTotal.Maximum = max > 0 ? max : 1;
            pbTotal.Value = 0;
            panelControls.Enabled = false;
            stlaState.Text = message;
        }

        public void StatisticsStopProcess()
        {
            pbTotal.Value = 0;
            buCancelProcess.Enabled = false;
            panelControls.Enabled = true;
        }

        #endregion

        #region Template controls

        private void ChDateTimePrefix_CheckedChanged(object sender, EventArgs e)
        {
            var status = chDateTimePrefix.Checked;
            cbDateTimeStampFormat.Enabled = status;
            this._fileNameTemplate.UseDateTimePart = status;
            if (status)
                this._fileNameTemplate.DateTimePart = cbDateTimeStampFormat.Text;
        }

        private void ChCounter_CheckedChanged(object sender, EventArgs e)
        {
            var status = chCounter.Checked;
            edCounterSuffix.Enabled = chCounter.Checked;
            this._fileNameTemplate.UseCounterSuffix = chCounter.Checked;
            if (status)
                this._fileNameTemplate.CounterSuffix = edCounterSuffix.Text;
        }

        private void ChSuffixDelimiter_CheckedChanged(object sender, EventArgs e)
        {
            var status = chSuffixDelimiter.Checked;
            edSuffixDelimiter.Enabled = status;
            this._fileNameTemplate.UseSuffixDelimiter = status;
            if (status)
                this._fileNameTemplate.SuffixDelimiter = edSuffixDelimiter.Text;
        }

        private void ChUseCameraName_CheckedChanged(object sender, EventArgs e)
        {
            this._fileNameTemplate.UseCameraName = chUseCameraName.Checked;
        }

        private void ChUseImageSize_CheckedChanged(object sender, EventArgs e)
        {
            this._fileNameTemplate.UseImageSize = chUseImageSize.Checked;
        }

        private void ChImageOrientation_CheckedChanged(object sender, EventArgs e)
        {
            this._fileNameTemplate.UseImageOrientation = chImageOrientation.Checked;
        }

        private void EdFilePrefix_TextChanged(object sender, EventArgs e)
        {
            this._fileNameTemplate.ImageFileNamePrefix = edFilePrefix.Text;
        }

        private void CbDateTimeStampFormat_SelectedIndexChanged(object sender, EventArgs e)
        {
            this._fileNameTemplate.DateTimePart = cbDateTimeStampFormat.Text;
        }

        private void EdCounterSuffix_TextChanged(object sender, EventArgs e)
        {
            this._fileNameTemplate.CounterSuffix = edCounterSuffix.Text;
        }

        private void EdSuffixDelimiter_TextChanged(object sender, EventArgs e)
        {
            this._fileNameTemplate.SuffixDelimiter = edSuffixDelimiter.Text;
        }

        private void FileNameTemplate_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            edFileNameTemplateSample.Text = this._fileNameTemplate.Build();
        }

        #endregion

        #region Cancel

        private void ToolStripDropDownButton1_Click(object sender, EventArgs e)
        {
            if (refreshBgWorker != null && refreshBgWorker.IsBusy)
                refreshBgWorker.CancelAsync();
            if (analyzeBgWorker != null && analyzeBgWorker.IsBusy)
                analyzeBgWorker.CancelAsync();
            if (renameBgWorker != null && renameBgWorker.IsBusy)
                renameBgWorker.CancelAsync();
            if (exifBatchBgWorker != null && exifBatchBgWorker.IsBusy)
                exifBatchBgWorker.CancelAsync();
        }

        #endregion

        private void ChImageFilePrefix_CheckedChanged(object sender, EventArgs e)
        {
            var status = chImageFilePrefix.Checked;
            edFilePrefix.Enabled = status;
            this._fileNameTemplate.UseImageFilePrefixPart = status;
            if (status)
                this._fileNameTemplate.ImageFileNamePrefix = edFilePrefix.Text;
        }

        private void CloseToolStripMenuItem_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void HelpToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using (var helpForm = new HelpForm())
                helpForm.ShowDialog(this);
        }

        private void AboutProgramToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using (var aboutForm = new AboutForm())
                aboutForm.ShowDialog(this);
        }

        private void ChSoftware_CheckedChanged(object sender, EventArgs e)
        {
            this._fileNameTemplate.UseSoftwareName = chUseSoftwareName.Checked;
        }

        private void CbFileTypes_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (sender is ComboBox cb)
            {
                if (appState.FileTypesSelectedIndex != cb.SelectedIndex)
                {
                    BuRefresh_Click(sender, e);
                    appState.FileTypesSelectedIndex = cb.SelectedIndex;
                }
            }
        }

        private void laPath_TextChanged(object sender, EventArgs e)
        {
        }

        private void laPath_Leave(object sender, EventArgs e)
        {
            folderBrowserDialog1.SelectedPath = laPath.Text;
        }
    }
}
