using System;
using System.IO;
using System.Linq;
using ExifImageRenamer.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ExifRenamer.Tests
{
    [TestClass]
    public class FileScanServiceTests
    {
        private string _testDir;

        [TestInitialize]
        public void Setup()
        {
            _testDir = Path.Combine(Path.GetTempPath(), "ExifRenamerScanTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_testDir);
        }

        [TestCleanup]
        public void Cleanup()
        {
            try { Directory.Delete(_testDir, true); } catch { }
        }

        [TestMethod]
        public void NormalizeExtensions_TrimsWhitespaceAndLeadingDots()
        {
            CollectionAssert.AreEqual(new[] { "JPG", "JPEG", "TIF", "TIFF" },
                FileScanService.NormalizeExtensions("jpg; jpeg; .tif; .tiff;"));
        }

        [TestMethod]
        public void NormalizeExtensions_EmptyOrWildcard_MatchesAll()
        {
            CollectionAssert.AreEqual(new[] { "*.*" }, FileScanService.NormalizeExtensions(" ; "));
            CollectionAssert.AreEqual(new[] { "*.*" }, FileScanService.NormalizeExtensions("jpg; *.*; png"));
        }

        [TestMethod]
        public void MatchesExtension_IsCaseInsensitiveAndIgnoresWhitespace()
        {
            Assert.IsTrue(FileScanService.MatchesExtension(".JPEG", new[] { "jpg", " jpeg " }));
            Assert.IsTrue(FileScanService.MatchesExtension(".TIF", new[] { "TIF", "TIFF" }));
            Assert.IsFalse(FileScanService.MatchesExtension(".PNG", new[] { "JPG", "JPEG" }));
        }

        [TestMethod]
        public void Scan_JpegFilter_IncludesJpgAndJpegButNotOtherExtensions()
        {
            foreach (var name in new[] { "one.jpg", "two.jpeg", "three.png", "four.txt" })
                File.WriteAllBytes(Path.Combine(_testDir, name), new byte[] { 1, 2, 3 });

            var results = new FileScanService().Scan(_testDir,
                FileScanService.NormalizeExtensions("jpg; jpeg;"), false, null);

            CollectionAssert.AreEquivalent(new[] { "one.jpg", "two.jpeg" },
                results.Select(item => Path.GetFileName(item.FullName)).ToArray());
        }

        [TestMethod]
        public void Scan_TiffFilter_IncludesTifAndTiff()
        {
            foreach (var name in new[] { "one.tif", "two.tiff", "three.jpg" })
                File.WriteAllBytes(Path.Combine(_testDir, name), new byte[] { 1, 2, 3 });

            var results = new FileScanService().Scan(_testDir,
                FileScanService.NormalizeExtensions("tif; tiff"), false, null);

            CollectionAssert.AreEquivalent(new[] { "one.tif", "two.tiff" },
                results.Select(item => Path.GetFileName(item.FullName)).ToArray());
        }
    }
}
