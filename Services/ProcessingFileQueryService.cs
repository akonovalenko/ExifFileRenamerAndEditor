using ExifFileRenamer;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ExifImageRenamer.Services
{
    /// <summary>
    /// Filters processed files by their image and EXIF metadata.
    /// </summary>
    internal sealed class ProcessingFileQueryService : IProcessingFileQueryService
    {
        /// <summary>
        /// Returns the bitmap image files that do not contain EXIF metadata.
        /// </summary>
        /// <param name="files">The files to filter.</param>
        /// <returns>A list of bitmap image files that do not contain EXIF metadata.</returns>
        public List<IProcessingFileInfo> GetBitmapFilesWithoutExif(IEnumerable<IProcessingFileInfo> files)
        {
            return Filter(files, file => !file.IsExifImage && file.IsBitmapImage);
        }

        /// <summary>
        /// Gets the processing files that contain EXIF image data.
        /// </summary>
        /// <param name="files">The processing files to filter.</param>
        /// <returns>A list containing the processing files that contain EXIF image data.</returns>
        public List<IProcessingFileInfo> GetFilesWithExif(IEnumerable<IProcessingFileInfo> files)
        {
            return Filter(files, file => file.IsExifImage);
        }

        /// <summary>
        /// Gets processing files that have a valid EXIF original date and time.
        /// </summary>
        /// <param name="files">The processing files to filter.</param>
        /// <returns>A list of processing files with EXIF original date and time metadata.</returns>
        public List<IProcessingFileInfo> GetFilesWithExifDate(IEnumerable<IProcessingFileInfo> files)
        {
            return Filter(files, file => file.IsExifImage && file.Exif != null &&
                file.Exif.OriginalDateTime != default(DateTime));
        }

        /// <summary>
        /// Filters processing file information using the specified predicate.
        /// </summary>
        /// <param name="files">The collection of processing file information to filter.</param>
        /// <param name="predicate">The function used to test each processing file.</param>
        /// <returns>A list containing processing file information that match the predicate.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="files" /> is <see langword="null" />.</exception>
        private static List<IProcessingFileInfo> Filter(
            IEnumerable<IProcessingFileInfo> files,
            Func<IProcessingFileInfo, bool> predicate)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));

            return files.Where(predicate).ToList();
        }
    }
}
