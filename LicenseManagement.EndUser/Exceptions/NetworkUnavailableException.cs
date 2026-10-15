using System;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Authentication;

namespace LicenseManagement.EndUser.Exceptions
{
    /// <summary>Why the license server could not be reached, as far as the client can tell.</summary>
    public enum NetworkFailureReason
    {
        /// <summary>The cause could not be determined.</summary>
        Unknown,

        /// <summary>DNS returned no address for the server — typically a company DNS filter,
        /// or a network where only the web proxy may resolve outside names.</summary>
        NameResolution,

        /// <summary>The TLS handshake failed — often an HTTPS-inspecting proxy or security product.</summary>
        SecureConnection,

        /// <summary>A web proxy refused or failed the connection.</summary>
        Proxy,

        /// <summary>The server did not answer within <see cref="LicenseHandlingOptions.RequestTimeout"/>.</summary>
        Timeout,

        /// <summary>The address was found but the connection was refused or dropped.</summary>
        Connection
    }

    /// <summary>
    /// Thrown when the library cannot reach the license server. Distinct from <see cref="ComputerOfflineException"/>
    /// in that this also covers DNS failures, TLS handshake failures, and proxy/firewall blocks.
    /// <see cref="Reason"/> says which, and <see cref="Exception.Message"/> is written for the end user.
    /// </summary>
    [Serializable]
    public class NetworkUnavailableException : Exception
    {
        public NetworkUnavailableException()
            : base("Could not connect to the license server. Check internet connection, DNS, and firewall/proxy settings.") { }

        public NetworkUnavailableException(string message, Exception inner) : base(message, inner) { }

        public NetworkUnavailableException(string message, Exception inner, NetworkFailureReason reason, string host)
            : base(message, inner)
        {
            Reason = reason;
            Host = host;
        }

        protected NetworkUnavailableException(
          System.Runtime.Serialization.SerializationInfo info,
          System.Runtime.Serialization.StreamingContext context) : base(info, context) { }

        /// <summary>What went wrong, so a UI can offer the right way out (e.g. install the file by hand).</summary>
        public NetworkFailureReason Reason { get; }

        /// <summary>The server host the client tried to reach, e.g. license-management.com.</summary>
        public string Host { get; }

        /// <summary>
        /// Builds the end-user exception for a transport failure, naming the cause where the
        /// inner exceptions reveal it. Every HttpRequestException used to read "could not
        /// connect", which sent users chasing their internet connection when their DNS was
        /// simply refusing to resolve the server.
        /// </summary>
        public static NetworkUnavailableException FromHttpRequestException(HttpRequestException exception, string host)
        {
            var reason = Classify(exception);
            return new NetworkUnavailableException(MessageFor(reason, host), exception, reason, host);
        }

        /// <summary>The request timed out on every attempt.</summary>
        public static NetworkUnavailableException ForTimeout(string host, TimeSpan timeout)
        {
            var message = $"{host} did not answer within {timeout.TotalSeconds:F0} seconds. " +
                          "The network may be slow or blocking it. Try again, or install the license file by hand.";
            return new NetworkUnavailableException(message, null, NetworkFailureReason.Timeout, host);
        }

        internal static NetworkFailureReason Classify(Exception exception)
        {
#if NET8_0_OR_GREATER
            if (exception is HttpRequestException http)
            {
                switch (http.HttpRequestError)
                {
                    case HttpRequestError.NameResolutionError: return NetworkFailureReason.NameResolution;
                    case HttpRequestError.SecureConnectionError: return NetworkFailureReason.SecureConnection;
                    case HttpRequestError.ProxyTunnelError: return NetworkFailureReason.Proxy;
                    case HttpRequestError.ConnectionError: return ClassifyInner(exception, NetworkFailureReason.Connection);
                }
            }
#endif
            return ClassifyInner(exception, NetworkFailureReason.Unknown);
        }

        static NetworkFailureReason ClassifyInner(Exception exception, NetworkFailureReason fallback)
        {
            for (var e = exception; e != null; e = e.InnerException)
            {
                if (e is SocketException socket)
                {
                    switch (socket.SocketErrorCode)
                    {
                        case SocketError.HostNotFound:   // 11001
                        case SocketError.NoData:         // 11004 "name is valid, but no data of the requested type"
                        case SocketError.TryAgain:       // 11002
                            return NetworkFailureReason.NameResolution;
                        case SocketError.TimedOut:
                            return NetworkFailureReason.Timeout;
                        default:
                            return NetworkFailureReason.Connection;
                    }
                }

                if (e is AuthenticationException)
                    return NetworkFailureReason.SecureConnection;

                // net481 WebException statuses arrive as the inner exception's Status
                if (e is System.Net.WebException web)
                {
                    switch (web.Status)
                    {
                        case System.Net.WebExceptionStatus.NameResolutionFailure: return NetworkFailureReason.NameResolution;
                        case System.Net.WebExceptionStatus.ProxyNameResolutionFailure: return NetworkFailureReason.Proxy;
                        case System.Net.WebExceptionStatus.SecureChannelFailure:
                        case System.Net.WebExceptionStatus.TrustFailure: return NetworkFailureReason.SecureConnection;
                        case System.Net.WebExceptionStatus.Timeout: return NetworkFailureReason.Timeout;
                        case System.Net.WebExceptionStatus.ConnectFailure: return NetworkFailureReason.Connection;
                    }
                }
            }
            return fallback;
        }

        internal static string MessageFor(NetworkFailureReason reason, string host)
        {
            switch (reason)
            {
                case NetworkFailureReason.NameResolution:
                    return $"This computer's network could not find {host}. A company DNS filter or firewall is probably blocking it. " +
                           $"Ask your IT team to allow {host}, or install the license file by hand.";
                case NetworkFailureReason.SecureConnection:
                    return $"A secure connection to {host} could not be set up. A proxy or security product may be inspecting HTTPS traffic. " +
                           $"Ask your IT team to allow {host}, or install the license file by hand.";
                case NetworkFailureReason.Proxy:
                    return $"The network proxy refused the connection to {host}. Ask your IT team to allow {host}, or install the license file by hand.";
                case NetworkFailureReason.Timeout:
                    return $"{host} did not answer in time. The network may be slow or blocking it. Try again, or install the license file by hand.";
                default:
                    return $"Could not connect to {host}. Check the internet connection and firewall, or install the license file by hand.";
            }
        }
    }
}
