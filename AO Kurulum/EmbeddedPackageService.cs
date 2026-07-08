using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace AOKurulum
{
    public static class EmbeddedPackageService
    {
        private static readonly byte[] FooterSignature = { 0x41, 0x58, 0x50, 0x4B, 0x47, 0x30, 0x31 };

        public static bool TryExtractPackage(string executablePath, out string extractedDirectory)
        {
            return TryExtractPackage(executablePath, out extractedDirectory, out _);
        }

        public static bool TryExtractPackage(string executablePath, out string extractedDirectory, out string failureReason)
        {
            extractedDirectory = string.Empty;
            failureReason = string.Empty;
            if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
            {
                failureReason = "Yürütülebilir dosya bulunamadı.";
                return false;
            }

            using FileStream stream = new FileStream(executablePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            int footerLength = FooterSignature.Length + sizeof(long);
            if (stream.Length <= footerLength)
            {
                failureReason = "Dosya boyutu gömülü paket için yetersiz.";
                return false;
            }

            const int scanWindowSize = 16 * 1024 * 1024;
            long scanStart = Math.Max(0, stream.Length - scanWindowSize);
            int scanLength = (int)(stream.Length - scanStart);
            byte[] tailBuffer = new byte[scanLength];
            stream.Seek(scanStart, SeekOrigin.Begin);
            int read = 0;
            while (read < tailBuffer.Length)
            {
                int bytesRead = stream.Read(tailBuffer, read, tailBuffer.Length - read);
                if (bytesRead <= 0)
                    break;
                read += bytesRead;
            }
            if (read != tailBuffer.Length)
            {
                failureReason = "Dosya sonu okunamadı.";
                return false;
            }

            long payloadOffset = -1;
            long payloadLength = -1;
            int maxSignatureStart = tailBuffer.Length - footerLength;
            for (int i = maxSignatureStart; i >= 0; i--)
            {
                bool signatureMatches = true;
                for (int s = 0; s < FooterSignature.Length; s++)
                {
                    if (tailBuffer[i + s] != FooterSignature[s])
                    {
                        signatureMatches = false;
                        break;
                    }
                }
                if (!signatureMatches)
                    continue;

                long lengthCandidate = BitConverter.ToInt64(tailBuffer, i + FooterSignature.Length);
                long signatureAbsoluteOffset = scanStart + i;
                long payloadOffsetCandidate = signatureAbsoluteOffset - lengthCandidate;
                if (lengthCandidate <= 0)
                    continue;
                if (payloadOffsetCandidate < 0)
                    continue;
                if (payloadOffsetCandidate + lengthCandidate != signatureAbsoluteOffset)
                    continue;

                payloadLength = lengthCandidate;
                payloadOffset = payloadOffsetCandidate;
                break;
            }

            if (payloadOffset < 0 || payloadLength <= 0)
            {
                failureReason = "Gömülü paket imzası bulunamadı.";
                return false;
            }

            stream.Seek(payloadOffset, SeekOrigin.Begin);
            byte[] payloadBytes = new byte[payloadLength];
            int totalRead = 0;
            while (totalRead < payloadBytes.Length)
            {
                int bytesRead = stream.Read(payloadBytes, totalRead, payloadBytes.Length - totalRead);
                if (bytesRead <= 0)
                    break;
                totalRead += bytesRead;
            }

            if (totalRead != payloadBytes.Length)
            {
                failureReason = "Gömülü paket verisi tam okunamadı.";
                return false;
            }

            string tempRoot = Path.Combine(Path.GetTempPath(), "AO_EmbeddedPackages");
            Directory.CreateDirectory(tempRoot);
            string targetDirectory = Path.Combine(tempRoot, "pkg_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(targetDirectory);

            try
            {
                using MemoryStream payloadStream = new MemoryStream(payloadBytes);
                using ZipArchive archive = new ZipArchive(payloadStream, ZipArchiveMode.Read);
                archive.ExtractToDirectory(targetDirectory, true);
            }
            catch (Exception ex)
            {
                failureReason = "Gömülü paket açılamadı: " + ex.Message;
                return false;
            }
            extractedDirectory = targetDirectory;
            return true;
        }

        public static void BuildSingleFileInstaller(string templateExePath, string packageDirectory, string outputExePath, CompressionLevel compressionLevel, bool copyRuntimeCompanions, string runtimeCompanionSourceExePath = "")
        {
            if (!File.Exists(templateExePath))
                throw new FileNotFoundException("Template exe bulunamadı.", templateExePath);
            if (!Directory.Exists(packageDirectory))
                throw new DirectoryNotFoundException("Paket klasörü bulunamadı: " + packageDirectory);

            string payloadZipPath = Path.Combine(Path.GetTempPath(), "AO_payload_" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                if (File.Exists(payloadZipPath))
                    File.Delete(payloadZipPath);
                ZipFile.CreateFromDirectory(packageDirectory, payloadZipPath, compressionLevel, false);

                byte[] payloadBytes = File.ReadAllBytes(payloadZipPath);
                string outputDirectory = Path.GetDirectoryName(outputExePath) ?? AppContext.BaseDirectory;
                Directory.CreateDirectory(outputDirectory);
                if (copyRuntimeCompanions)
                    CopyTemplateRuntimeFiles(string.IsNullOrWhiteSpace(runtimeCompanionSourceExePath) ? templateExePath : runtimeCompanionSourceExePath, outputDirectory);

                using FileStream output = new FileStream(outputExePath, FileMode.Create, FileAccess.Write, FileShare.None);
                using FileStream template = new FileStream(templateExePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                template.CopyTo(output);
                output.Write(payloadBytes, 0, payloadBytes.Length);
                output.Write(FooterSignature, 0, FooterSignature.Length);
                output.Write(BitConverter.GetBytes((long)payloadBytes.Length), 0, sizeof(long));
            }
            finally
            {
                if (File.Exists(payloadZipPath))
                    File.Delete(payloadZipPath);
            }
        }

        private static void CopyTemplateRuntimeFiles(string templateExePath, string outputDirectory)
        {
            string templateDirectory = Path.GetDirectoryName(templateExePath) ?? string.Empty;
            string templateBaseName = Path.GetFileNameWithoutExtension(templateExePath);
            if (string.IsNullOrWhiteSpace(templateDirectory) || string.IsNullOrWhiteSpace(templateBaseName))
                return;

            string[] runtimeFiles =
            {
                templateBaseName + ".dll",
                templateBaseName + ".deps.json",
                templateBaseName + ".runtimeconfig.json"
            };

            foreach (string fileName in runtimeFiles)
            {
                string sourcePath = Path.Combine(templateDirectory, fileName);
                if (!File.Exists(sourcePath))
                    continue;
                string targetPath = Path.Combine(outputDirectory, fileName);
                File.Copy(sourcePath, targetPath, true);
            }
        }
    }
}
