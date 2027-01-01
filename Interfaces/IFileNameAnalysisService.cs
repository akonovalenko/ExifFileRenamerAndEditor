using ExifFileRenamer;
using System;
using System.Collections.Generic;

namespace ExifImageRenamer.Services
{
    /// <summary>
    /// Provides file name analysis for a collection of processing files.
    /// </summary>
    internal interface IFileNameAnalysisService
    {
        /// <summary>
        /// Analyzes the specified files and determines the resulting file names.
        /// </summary>
        /// <param name="files">The files to analyze.</param>
        /// <param name="skipUnprocessed">Whether files that have not been processed should be skipped.</param>
        /// <param name="fileNameTemplate">The template used to generate file names.</param>
        /// <param name="analysisStarted">The callback invoked when analysis begins, with the total number of files.</param>
        /// <param name="progressChanged">The callback invoked when analysis progress changes, with the number of processed files.</param>
        /// <param name="cancellationRequested">The function that indicates whether analysis should be cancelled.</param>
        /// <returns>The number of files analyzed.</returns>
        int Analyze(
            IEnumerable<IProcessingFileInfo> files,
            bool skipUnprocessed,
            IFileNameTemplate fileNameTemplate,
            Action<int> analysisStarted,
            Action<int> progressChanged,
            Func<bool> cancellationRequested);
    }
}
