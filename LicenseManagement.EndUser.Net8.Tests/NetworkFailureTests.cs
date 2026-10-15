using System.Net.Http;
using System.Net.Sockets;
using System.Security.Authentication;
using LicenseManagement.EndUser.Exceptions;
using Xunit;

namespace LicenseManagement.EndUser.Net8.Tests
{
    /// <summary>
    /// The licence dialog shows the exception message to the end user. Every transport failure
    /// used to read "Could not connect to the license server", which is what Autodesk's
    /// reviewer saw when their DNS returned NO DATA (WSAENODATA, 11004) for the server - a
    /// filtered network, not a missing connection. These pin the cause the user is told.
    /// Hermetic: no network, no registry.
    /// </summary>
    public class NetworkFailureTests
    {
        private const string Host = "license-management.com";

        [Theory]
        [InlineData(SocketError.NoData)]        // 11004 - the exact Autodesk failure
        [InlineData(SocketError.HostNotFound)]  // 11001
        [InlineData(SocketError.TryAgain)]      // 11002
        public void A_DNS_failure_is_reported_as_name_resolution_and_names_the_host_to_allow(SocketError dnsError)
        {
            var http = new HttpRequestException("The requested name is valid, but no data of the requested type was found.",
                new SocketException((int)dnsError));

            var e = NetworkUnavailableException.FromHttpRequestException(http, Host);

            Assert.Equal(NetworkFailureReason.NameResolution, e.Reason);
            Assert.Equal(Host, e.Host);
            Assert.Contains("allow " + Host, e.Message);
            Assert.Contains("license file by hand", e.Message);
            Assert.Same(http, e.InnerException);
        }

        [Fact]
        public void The_net8_name_resolution_category_is_recognised_without_a_socket_exception()
        {
            var http = new HttpRequestException(HttpRequestError.NameResolutionError, "No such host is known.");

            Assert.Equal(NetworkFailureReason.NameResolution, NetworkUnavailableException.FromHttpRequestException(http, Host).Reason);
        }

        [Fact]
        public void A_failed_TLS_handshake_is_reported_as_a_secure_connection_problem()
        {
            var http = new HttpRequestException("The SSL connection could not be established.",
                new AuthenticationException("The remote certificate is invalid."));

            Assert.Equal(NetworkFailureReason.SecureConnection, NetworkUnavailableException.FromHttpRequestException(http, Host).Reason);
        }

        [Fact]
        public void A_proxy_tunnel_failure_is_reported_as_a_proxy_problem()
        {
            var http = new HttpRequestException(HttpRequestError.ProxyTunnelError, "The proxy tunnel request to proxy failed with status code '407'.");

            var e = NetworkUnavailableException.FromHttpRequestException(http, Host);

            Assert.Equal(NetworkFailureReason.Proxy, e.Reason);
            Assert.Contains("proxy", e.Message);
        }

        [Fact]
        public void A_refused_connection_is_not_mistaken_for_DNS()
        {
            var http = new HttpRequestException("No connection could be made because the target machine actively refused it.",
                new SocketException((int)SocketError.ConnectionRefused));

            Assert.Equal(NetworkFailureReason.Connection, NetworkUnavailableException.FromHttpRequestException(http, Host).Reason);
        }

        [Fact]
        public void A_timeout_names_the_host_and_the_wait()
        {
            var e = NetworkUnavailableException.ForTimeout(Host, System.TimeSpan.FromSeconds(15));

            Assert.Equal(NetworkFailureReason.Timeout, e.Reason);
            Assert.Contains(Host, e.Message);
            Assert.Contains("15 seconds", e.Message);
        }
    }
}
