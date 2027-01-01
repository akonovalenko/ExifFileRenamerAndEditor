using ExifFileRenamer;
using System;
using System.Collections.Generic;

namespace ExifImageRenamer.Services
{
    /// <summary>
    /// Applies filename templates to selected files in date order.
    /// </summary>
    internal sealed class FileNameAnalysisService : IFileNameAnalysisService
    {
        private readonly FileNameFactory _fileNameFactory = new FileNameFactory();

        /// <summary>
        /// Analyzes selected files and generates file names using the specified template.
        /// </summary>
        /// <remarks>Analysis stops before processing the remaining files when cancellation is
        /// requested.</remarks>
        /// <param name="files">The files to evaluate.</param>
        /// <param name="skipUnprocessed">Whether to exclude selected files that are not EXIF images.</param>
        /// <param name="fileNameTemplate">The template used to generate file names.</param>
        /// <param name="analysisStarted">Called with the total number of selected files before analysis starts.</param>
        /// <param name="progressChanged">Called with the completed progress percentage during analysis.</param>
        /// <param name="cancellationRequested">Called to determine whether analysis should be canceled.</param>
        /// <returns>The total number of selected files, or zero when no files are selected.</returns>
        /// <exception cref="ArgumentNullException">Thrown when files or fileNameTemplate is null.</exception>
        public int Analyze(
            IEnumerable<IProcessingFileInfo> files,
            bool skipUnprocessed,
            IFileNameTemplate fileNameTemplate,
            Action<int> analysisStarted,
            Action<int> progressChanged,
            Func<bool> cancellationRequested)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));
            if (fileNameTemplate == null)
                throw new ArgumentNullException(nameof(fileNameTemplate));

            var selectedItems = new List<IProcessingFileInfo>();
            foreach (var file in files)
            {
                if (file.Selected && (!skipUnprocessed || file.IsExifImage))
                    selectedItems.Add(file);
            }

            int totalCount = selectedItems.Count;
            if (totalCount == 0)
                return 0;

            selectedItems.Sort(CompareFilesForNaming);
            analysisStarted?.Invoke(totalCount);

            for (int i = 0; i < totalCount; i++)
            {
                this._fileNameFactory.Create(fileNameTemplate, selectedItems[i], i + 1);
                progressChanged?.Invoke(i * 100 / totalCount);

                if (cancellationRequested?.Invoke() == true)
                    break;
            }

            return totalCount;
        }

        /// <summary>
        /// Compares two files for ordering by capture date and source file name.
        /// </summary>
        /// <remarks>Uses the EXIF original date/time for EXIF images when available; otherwise, uses the
        /// file creation date. The source file name provides the tie-breaker.</remarks>
        /// <param name="first">The first file to compare.</param>
        /// <param name="second">The second file to compare.</param>
        /// <returns>A negative value if the first file precedes the second, zero if they are equal, or a positive value if the
        /// first file follows the second.</returns>
        private static int CompareFilesForNaming(IProcessingFileInfo first, IProcessingFileInfo second)
        {
            var firstDate = first.IsExifImage && first.Exif != null && first.Exif.OriginalDateTime != default
                ? first.Exif.OriginalDateTime
                : first.CreatedOn;
            var secondDate = second.IsExifImage && second.Exif != null && second.Exif.OriginalDateTime != default
                ? second.Exif.OriginalDateTime
                : second.CreatedOn;

            int dateComparison = firstDate.CompareTo(secondDate);
            return dateComparison != 0
                ? dateComparison
                : string.Compare(first.SourceFileName, second.SourceFileName, StringComparison.CurrentCulture);
        }
    }
}
