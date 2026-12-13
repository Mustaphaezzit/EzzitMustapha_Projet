using Microsoft.AspNetCore.Mvc.Filters;

namespace EzzitMustapha_MVC.Filters
{
    // En-têtes des pages publiques de scan : rien en cache, aucun référent transmis, pas d'indexation.
    public class PrivateScanHeadersAttribute : ActionFilterAttribute
    {
        public override void OnResultExecuting(ResultExecutingContext context)
        {
            var headers = context.HttpContext.Response.Headers;
            headers.CacheControl = "no-store";
            headers.Pragma = "no-cache";
            headers["Referrer-Policy"] = "no-referrer";
            headers["X-Robots-Tag"] = "noindex, nofollow";
            headers.XContentTypeOptions = "nosniff";

            base.OnResultExecuting(context);
        }
    }
}
