using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Extensions
{
    public static class ControllerToastExtensions
    {
        public static void ToastSuccess(this Controller controller, string message)
        {
            controller.TempData["Success"] = message;
            controller.ViewData["ToastSuccess"] = message;
        }

        public static void ToastError(this Controller controller, string message)
        {
            controller.TempData["Error"] = message;
            controller.ViewData["ToastError"] = message;
        }

        public static void ToastWarning(this Controller controller, string message)
        {
            controller.TempData["Warning"] = message;
            controller.ViewData["ToastWarning"] = message;
        }

        public static void ToastInfo(this Controller controller, string message)
        {
            controller.TempData["Info"] = message;
            controller.ViewData["ToastInfo"] = message;
        }
    }
}