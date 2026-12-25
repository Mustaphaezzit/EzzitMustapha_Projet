namespace EzzitMustapha_MVC.Models
{
    public class ErrorViewModel
    {
        public string? RequestId { get; set; }

        public bool ShowRequestId
        {
            get { return !string.IsNullOrEmpty(RequestId); }
        }

        public int StatusCode { get; set; } = 500;
        public string Title { get; set; } = "Une erreur est survenue";
        public string Message { get; set; } = "";
    }
}
