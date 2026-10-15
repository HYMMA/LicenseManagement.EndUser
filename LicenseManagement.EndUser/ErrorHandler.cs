using LicenseManagement.EndUser.Exceptions;
using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace LicenseManagement.EndUser
{
    internal class ErrorHandler : LicenseValidationHandler
    {
        public override void HandleContext(LicHandlingContext context)
        {
            throw Translate(context.Exception);
        }

        public override Task HandleContextAsync(LicHandlingContext context)
        {
            return Task.FromException(Translate(context.Exception));
        }

        // Both code paths must surface the same typed exception for the same underlying failure.
        // HttpRequestException means the request never got an HTTP answer; map it to
        // NetworkUnavailableException with the cause (DNS, TLS, proxy...) so callers can branch on
        // Reason and the user reads what actually failed instead of a generic "could not connect".
        private static Exception Translate(Exception source)
        {
            switch (source)
            {
                case null:
                    return new InvalidOperationException("ErrorHandler invoked without an exception in context.");
                case HttpRequestException httpEx:
                    return NetworkUnavailableException.FromHttpRequestException(httpEx, LicenseHandlingOptions.ServerHost);
                default:
                    return source;
            }
        }
    }
}
