using System.Drawing;
using System.IO;

namespace ExifImageRenamer.Services
{
    /// <summary>
    /// Loads image previews without locking source files and applies EXIF orientation.
    /// </summary>
    internal sealed class ImagePreviewService : IImagePreviewService
    {
        /// <summary>
        /// Loads an image from a file and applies its EXIF orientation.
        /// </summary>
        /// <param name="fileName">The full path of the image file to load.</param>
        /// <returns>A bitmap containing the oriented image.</returns>
        public Bitmap LoadOrientedImage(string fileName)
        {
            var bytes = File.ReadAllBytes(fileName);
            using (var stream = new MemoryStream(bytes))
            using (var image = Image.FromStream(stream))
            {
                var bitmap = new Bitmap(image);
                try
                {
                    ImageOrientationService.ApplyExifOrientation(bitmap);
                    return bitmap;
                }
                catch
                {
                    bitmap.Dispose();
                    throw;
                }
            }
        }
    }
}
