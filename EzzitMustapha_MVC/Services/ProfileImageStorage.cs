namespace EzzitMustapha_MVC.Services
{
    // Photos de profil et de couverture : App_Data/Profiles (hors wwwroot, jamais d'URL directe),
    // nom aléatoire, JPG / PNG / WEBP vérifiés par leurs premiers octets.
    // Servies par ProfileController, à leur propriétaire seulement.
    public class ProfileImageStorage
    {
        public const long MaxFileSizeBytes = 5 * 1024 * 1024;   // 5 Mo

        private readonly string _folder;

        public ProfileImageStorage(IWebHostEnvironment env)
        {
            _folder = Path.Combine(env.ContentRootPath, "App_Data", "Profiles");
            Directory.CreateDirectory(_folder);
        }

        // true si le fichier est une vraie image acceptée ; sinon error contient le message à afficher
        public bool TryValidate(IFormFile? file, out string extension, out string error)
        {
            extension = "";
            error = "";

            if (file == null || file.Length == 0)
            {
                error = "Choisissez une image.";
                return false;
            }
            if (file.Length > MaxFileSizeBytes)
            {
                error = "L'image ne doit pas dépasser 5 Mo.";
                return false;
            }

            extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (extension != ".jpg" && extension != ".jpeg" && extension != ".png" && extension != ".webp")
            {
                error = "Format non supporté : envoyez une image JPG, PNG ou WEBP.";
                return false;
            }

            // L'extension se change facilement : on vérifie aussi le début du fichier
            if (!DocumentStorage.HasValidSignature(file, extension))
            {
                error = "Ce fichier n'est pas une vraie image JPG, PNG ou WEBP.";
                return false;
            }
            return true;
        }

        // Enregistre le fichier sous un nom aléatoire et renvoie ce nom (à garder en base)
        public string Save(IFormFile file, string extension)
        {
            string fileName = Guid.NewGuid().ToString("N") + extension;
            using (var stream = new FileStream(Path.Combine(_folder, fileName), FileMode.CreateNew))
            {
                file.CopyTo(stream);
            }
            return fileName;
        }

        // Chemin complet du fichier, ou null s'il n'existe pas.
        // Path.GetFileName garde seulement le nom : impossible de sortir du dossier avec « ../ »
        public string? GetFullPath(string? fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return null;
            string path = Path.Combine(_folder, Path.GetFileName(fileName));
            if (File.Exists(path)) return path;
            return null;
        }

        public bool Exists(string? fileName)
        {
            return GetFullPath(fileName) != null;
        }

        public void Delete(string? fileName)
        {
            string? path = GetFullPath(fileName);
            if (path != null) File.Delete(path);
        }
    }
}
