using System;
using System.Windows.Forms;

namespace ExifFileRenamer
{
    static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var fileNameAnalysisService = new ExifImageRenamer.Services.FileNameAnalysisService();
            var imagePreviewService = new ExifImageRenamer.Services.ImagePreviewService();
            var processingFileQueryService = new ExifImageRenamer.Services.ProcessingFileQueryService();
            Application.Run(new Form1(fileNameAnalysisService, imagePreviewService, processingFileQueryService));
        }
    }
}