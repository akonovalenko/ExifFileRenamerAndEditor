using ExifFileRenamer;
using System.Collections.Generic;

namespace ExifImageRenamer.Services
{
    /// <summary>
    /// Provides queries for selecting processing files based on their EXIF metadata.
    /// </summary>
    internal interface IProcessingFileQueryService
    {
        /// <summary>
        /// Gets bitmap files that do not contain EXIF metadata.
        /// </summary>
        /// <param name="files">The processing files to inspect.</param>
        /// <returns>A collection of bitmap processing files without EXIF metadata.</returns>
        List<IProcessingFileInfo> GetBitmapFilesWithoutExif(IEnumerable<IProcessingFileInfo> files);

        /// <summary>
        /// Returns the processing files that contain EXIF metadata.
        /// </summary>
        /// <param name="files">The processing files to filter.</param>
        /// <returns>A collection of processing files that contain EXIF metadata.</returns>
        List<IProcessingFileInfo> GetFilesWithExif(IEnumerable<IProcessingFileInfo> files);
        
        /// <summary>
        /// Returns processing files that contain an EXIF date.
        /// </summary>
        /// <param name="files">The processing files to filter.</param>
        /// <returns>Processing files that contain an EXIF date.</returns>
        List<IProcessingFileInfo> GetFilesWithExifDate(IEnumerable<IProcessingFileInfo> files);
    }
}
