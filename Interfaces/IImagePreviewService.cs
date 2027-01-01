using System.Drawing;

namespace ExifImageRenamer.Services
{
    /// <summary>
    /// Provides access to image previews with orientation metadata applied.
    /// </summary>
    internal interface IImagePreviewService
    {
        /// <summary>
        /// Loads an image with the correct orientation applied.
        /// </summary>
        /// <param name="fileName">The full path of the image file to load.</param>
        /// <returns>A <see cref="Bitmap"/> containing the oriented image.</returns>
        Bitmap LoadOrientedImage(string fileName);
    }
}
