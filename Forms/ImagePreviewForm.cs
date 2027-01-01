using ExifImageRenamer.Services;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace ExifImageRenamer.Forms
{
    internal enum PreviewExifAction
    {
        Edit,
        Add,
        Delete
    }

    /// <summary>Full-size image preview with EXIF actions and previous/next navigation.</summary>
    internal sealed class ImagePreviewForm : Form
    {
        private readonly PictureBox _pictureBox;
        private readonly Label _fileLabel;
        private readonly Button _previousButton;
        private readonly Button _nextButton;
        private readonly Button _editExifButton;
        private readonly Button _addExifButton;
        private readonly Button _deleteExifButton;
        private readonly IList<string> _imageFiles;
        private readonly IImagePreviewService _imagePreviewService;
        private readonly Func<string, bool> _hasExif;
        private readonly Func<string, PreviewExifAction, bool> _performExifAction;
        private int _currentIndex;

        public ImagePreviewForm(
            IList<string> imageFiles,
            int initialIndex,
            IImagePreviewService imagePreviewService,
            Func<string, bool> hasExif,
            Func<string, PreviewExifAction, bool> performExifAction)
        {
            if (imageFiles == null || imageFiles.Count == 0)
                throw new ArgumentException("At least one image is required.", nameof(imageFiles));

            _imageFiles = imageFiles;
            _currentIndex = Math.Max(0, Math.Min(initialIndex, imageFiles.Count - 1));
            _imagePreviewService = imagePreviewService ?? throw new ArgumentNullException(nameof(imagePreviewService));
            _hasExif = hasExif ?? throw new ArgumentNullException(nameof(hasExif));
            _performExifAction = performExifAction ?? throw new ArgumentNullException(nameof(performExifAction));

            StartPosition = FormStartPosition.CenterParent;
            Width = 1100;
            Height = 800;
            MinimumSize = new Size(500, 400);
            KeyPreview = true;
            BackColor = Color.FromArgb(32, 32, 32);
            BuildToolbar(out _fileLabel, out _previousButton, out _nextButton,
                out _editExifButton, out _addExifButton, out _deleteExifButton);

            _pictureBox = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = BackColor,
                TabStop = false
            };
            Controls.Add(_pictureBox);
            _pictureBox.SendToBack(); // Keep the top-docked toolbar above the fill-docked image.

            KeyDown += PreviewForm_KeyDown;
            _previousButton.Click += (s, e) => Navigate(-1);
            _nextButton.Click += (s, e) => Navigate(1);
            _editExifButton.Click += (s, e) => RunExifAction(PreviewExifAction.Edit);
            _addExifButton.Click += (s, e) => RunExifAction(PreviewExifAction.Add);
            _deleteExifButton.Click += (s, e) => RunExifAction(PreviewExifAction.Delete);

            LoadCurrentImage();
        }

        private void BuildToolbar(out Label fileLabel, out Button previous, out Button next,
            out Button edit, out Button add, out Button delete)
        {
            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 46,
                Padding = new Padding(8, 7, 8, 5),
                WrapContents = false,
                BackColor = Color.FromArgb(45, 45, 48)
            };

            previous = CreateButton("◀ Prev", 78);
            next = CreateButton("Next ▶", 78);
            edit = CreateButton("Edit Exif", 92);
            add = CreateButton("Add Exif", 92);
            delete = CreateButton("Delete Exif", 100);
            fileLabel = new Label
            {
                AutoSize = false,
                Width = 420,
                Height = 30,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.White,
                Padding = new Padding(10, 0, 0, 0)
            };

            toolbar.Controls.Add(previous);
            toolbar.Controls.Add(next);
            toolbar.Controls.Add(edit);
            toolbar.Controls.Add(add);
            toolbar.Controls.Add(delete);
            toolbar.Controls.Add(fileLabel);
            Controls.Add(toolbar);
        }

        private static Button CreateButton(string text, int width)
        {
            return new Button
            {
                Text = text,
                Width = width,
                Height = 30,
                Margin = new Padding(0, 0, 6, 0),
                FlatStyle = FlatStyle.System
            };
        }

        private void LoadCurrentImage()
        {
            var fileName = _imageFiles[_currentIndex];
            if (!File.Exists(fileName))
                throw new FileNotFoundException("The image file no longer exists.", fileName);

            var bitmap = this._imagePreviewService.LoadOrientedImage(fileName);
            var oldImage = this._pictureBox.Image;
            this._pictureBox.Image = bitmap;
            oldImage?.Dispose();

            Text = Path.GetFileName(fileName);
            _fileLabel.Text = string.Format("{0} / {1}   {2}", _currentIndex + 1, _imageFiles.Count, Path.GetFileName(fileName));
            _previousButton.Enabled = _currentIndex > 0;
            _nextButton.Enabled = _currentIndex < _imageFiles.Count - 1;
            var hasExif = _hasExif(fileName);
            _editExifButton.Enabled = hasExif;
            _deleteExifButton.Enabled = hasExif;
            _addExifButton.Enabled = !hasExif;
        }

        private void Navigate(int offset)
        {
            var nextIndex = _currentIndex + offset;
            if (nextIndex < 0 || nextIndex >= _imageFiles.Count)
                return;

            _currentIndex = nextIndex;
            try
            {
                LoadCurrentImage();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Unable to display image: " + ex.Message,
                    "Image Preview", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RunExifAction(PreviewExifAction action)
        {
            var fileName = _imageFiles[_currentIndex];
            try
            {
                if (_performExifAction(fileName, action))
                    LoadCurrentImage();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "EXIF operation failed: " + ex.Message,
                    "EXIF", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void PreviewForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                Close();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Left)
            {
                Navigate(-1);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Right)
            {
                Navigate(1);
                e.Handled = true;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                var image = _pictureBox?.Image;
                if (_pictureBox != null)
                    _pictureBox.Image = null;
                image?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
