namespace EzzitMustapha_MVC.Services
{
    public class DocumentStorage
    {
        private readonly string _storageFolder;
        private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 Mo max

        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".jpg", ".jpeg", ".png", ".webp"
        };

        public DocumentStorage(IWebHostEnvironment env)
        {
            // Stocké dans App_Data/Documents (hors wwwroot = jamais accessible par URL publique)
            _storageFolder = Path.Combine(env.ContentRootPath, "App_Data", "Documents");
            Directory.CreateDirectory(_storageFolder);
        }

        public bool TryValidate(IFormFile file, out string extension, out string error)
        {
            extension = Path.GetExtension(file.FileName ?? "").ToLowerInvariant();
            error = string.Empty;

            if (file.Length == 0)
            {
                error = "Le fichier est vide.";
                return false;
            }

            if (file.Length > MaxFileSizeBytes)
            {
                error = "La taille du fichier ne doit pas dépasser 5 Mo.";
                return false;
            }

            if (!AllowedExtensions.Contains(extension))
            {
                error = "Format non supporté. Envoyez un fichier PDF, JPG, PNG ou WEBP.";
                return false;
            }

            // L'extension se renomme facilement : on vérifie aussi les premiers octets du fichier
            if (!HasValidSignature(file, extension))
            {
                error = "Le contenu du fichier ne correspond pas à son format. Envoyez un vrai fichier PDF, JPG, PNG ou WEBP.";
                return false;
            }

            return true;
        }

        // Public : aussi utilisée par ProfileImageStorage pour les photos de profil
        public static bool HasValidSignature(IFormFile file, string extension)
        {
            var header = new byte[12];
            int read;
            using (var stream = file.OpenReadStream())
            {
                read = stream.Read(header, 0, header.Length);
            }

            switch (extension)
            {
                case ".pdf":
                    // %PDF-
                    return StartsWith(header, read, 0x25, 0x50, 0x44, 0x46, 0x2D);
                case ".jpg":
                case ".jpeg":
                    // FF D8 FF
                    return StartsWith(header, read, 0xFF, 0xD8, 0xFF);
                case ".png":
                    // 89 P N G \r \n 1A \n
                    return StartsWith(header, read, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A);
                case ".webp":
                    // "RIFF" + taille sur 4 octets + "WEBP"
                    return read >= 12
                           && StartsWith(header, read, 0x52, 0x49, 0x46, 0x46)
                           && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50;
                default:
                    return false;
            }
        }

        private static bool StartsWith(byte[] header, int read, params byte[] signature)
        {
            if (read < signature.Length) return false;
            for (int i = 0; i < signature.Length; i++)
            {
                if (header[i] != signature[i]) return false;
            }
            return true;
        }

        public string Save(IFormFile file, string extension)
        {
            var fileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
            var fullPath = Path.Combine(_storageFolder, fileName);

            using var stream = new FileStream(fullPath, FileMode.CreateNew);
            file.CopyTo(stream);

            return fileName;
        }

        // Chemin complet d'un document stocké, ou null s'il n'existe plus.
        // Path.GetFileName empêche toute sortie du dossier (ex. "..\..\appsettings.json").
        public string? GetFullPath(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return null;

            var fullPath = Path.Combine(_storageFolder, Path.GetFileName(fileName));
            return File.Exists(fullPath) ? fullPath : null;
        }

        public void Delete(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return;

            var fullPath = Path.Combine(_storageFolder, Path.GetFileName(fileName));
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }

        public static string ContentTypeFor(string extension)
        {
            switch (extension.ToLowerInvariant())
            {
                case ".pdf": return "application/pdf";
                case ".jpg":
                case ".jpeg": return "image/jpeg";
                case ".png": return "image/png";
                case ".webp": return "image/webp";
                default: return "application/octet-stream";
            }
        }
    }
}