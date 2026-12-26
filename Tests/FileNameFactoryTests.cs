using ExifFileRenamer;
using ExifImageRenamer.Code;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ExifRenamer.Tests
{
    [TestClass]
    public class FileNameFactoryTests
    {
        [DataTestMethod]
        [DataRow("Canon EOS: R5", "Canon EOS_ R5")]
        [DataRow("A/B\\C", "A_B_C")]
        [DataRow("Name*?<>|", "Name_____")]
        [DataRow("Trailing. ", "Trailing")]
        [DataRow(" leading and trailing ", "leading and trailing")]
        public void SanitizeFileName_ReplacesInvalidCharactersAndTrims(string input, string expected)
        {
            Assert.AreEqual(expected, FileHelper.SanitizeFileName(input));
        }

        [DataTestMethod]
        [DataRow("CON", "_CON")]
        [DataRow("con.txt", "_con.txt")]
        [DataRow("NUL.jpg", "_NUL.jpg")]
        [DataRow("COM1", "_COM1")]
        [DataRow("LPT9.log", "_LPT9.log")]
        [DataRow("CONIN$", "_CONIN$")]
        [DataRow("CONOUT$.txt", "_CONOUT$.txt")]
        public void SanitizeFileName_PrefixesReservedDeviceNames(string input, string expected)
        {
            Assert.AreEqual(expected, FileHelper.SanitizeFileName(input));
        }

        [TestMethod]
        public void SanitizeFileName_LeavesValidUnicodeNameUnchanged()
        {
            const string name = "Фотоаппарат-Камера_2026";
            Assert.AreEqual(name, FileHelper.SanitizeFileName(name));
        }

        [TestMethod]
        public void SanitizeFileName_OnlyDotsAndSpaces_ReturnsEmpty()
        {
            Assert.AreEqual(string.Empty, FileHelper.SanitizeFileName("...   "));
        }

        [TestMethod]
        public void SanitizeFileName_DoesNotChangeValidName()
        {
            const string name = "20261020_Canon-EOS_R5";
            Assert.AreEqual(name, FileHelper.SanitizeFileName(name));
        }
    }
}
