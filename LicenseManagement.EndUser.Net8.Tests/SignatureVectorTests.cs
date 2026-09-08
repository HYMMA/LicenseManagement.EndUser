using System;
using System.IO;
using System.Xml;
using LicenseManagement.EndUser;
using LicenseManagement.EndUser.Signature.Handlers;
using Xunit;

namespace LicenseManagement.EndUser.Net8.Tests
{
    /// <summary>
    /// Known-answer tests for licence signature verification on the net8 leg.
    ///
    /// PROVENANCE OF THE VECTORS (Vectors\*.xml): they were signed ONCE, offline, by
    /// tools that ran against System.Security.Cryptography.Xml 9.0.17 — the version this
    /// package shipped before the 10.0.x bump. They are therefore a cross-version vector:
    /// documents produced by the OLD stack that the CURRENT stack must still accept.
    /// Nothing in them is real; the keypair is throwaway and every identifier is the
    /// literal string FIXTURE. Both repositories are public.
    ///
    /// THE ENVELOPE SHAPE was transcribed from a live licence-server response, not from
    /// this library. The server emits enveloped-signature / c14n / RSA-SHA256 / SHA-256
    /// over the whole document with an empty Reference URI.
    /// </summary>
    public class SignatureVectorTests
    {
        // Algorithm URIs the licence server writes into every .lic file. Transcribed from
        // a live server response; they are the interop contract, so they are spelled out
        // here as literals rather than read from SignedXml's constants.
        private const string C14N = "http://www.w3.org/TR/2001/REC-xml-c14n-20010315";
        private const string RsaSha256 = "http://www.w3.org/2001/04/xmldsig-more#rsa-sha256";
        private const string Sha256 = "http://www.w3.org/2001/04/xmlenc#sha256";
        private const string EnvelopedSignature = "http://www.w3.org/2000/09/xmldsig#enveloped-signature";

        private static string Vector(string name)
            => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Vectors", name));

        private static bool Verify(string signedLicense, string publicKeyXml)
        {
            var preferences = new PublisherPreferences("VDR_FIXTURE", "PRD_FIXTURE", "PUB_FIXTURE")
            {
                PublicKey = publicKeyXml
            };
            var context = new LicHandlingContext(preferences);
            context.SetLicenseData(signedLicense, isFromServer: false);

            return new LicenseSignatureValidationHandler().IsSigValid(context);
        }

        // ---- The rule this package exists to enforce -------------------------------

        [Fact]
        public void A_licence_signed_by_the_previous_crypto_stack_still_verifies()
        {
            // Expected TRUE because the vector was signed with the matching private key
            // and has not been altered since. This is the whole point of the file: if a
            // crypto package upgrade ever changes canonicalisation, digest handling or
            // transform acceptance, every already-issued .lic in the field stops working
            // and this test goes red first.
            Assert.True(Verify(Vector("valid-license.xml"), Vector("public-key.xml")));
        }

        [Fact]
        public void A_single_character_change_in_the_signed_payload_is_rejected()
        {
            // tampered-license.xml is valid-license.xml with "Fixture Product" changed to
            // "Fixture Prodvct" — one letter, inside the signed content, signature block
            // untouched. Expected FALSE: the digest no longer matches.
            Assert.False(Verify(Vector("tampered-license.xml"), Vector("public-key.xml")));
        }

        [Fact]
        public void A_licence_signed_by_a_different_key_is_rejected()
        {
            // Expected FALSE: wrong-public-key.xml is an unrelated 2048-bit RSA key.
            // Guards against a verifier that reports success without checking the key.
            Assert.False(Verify(Vector("valid-license.xml"), Vector("wrong-public-key.xml")));
        }

        // ---- Security rules stated in the handler's own contract --------------------

        [Fact]
        public void A_key_that_carries_private_material_is_refused_even_though_the_signature_is_good()
        {
            // The rule: a publisher who pastes a PRIVATE key would still get a passing
            // signature (the public half is a subset), and would then ship their signing
            // key inside every binary. The SDK must refuse instead.
            // Expected FALSE even though the same key signed the document.
            Assert.False(Verify(Vector("valid-license.xml"), Vector("private-key.xml")));
        }

        [Theory]
        [InlineData("<P>")]
        [InlineData("<Q>")]
        [InlineData("<D>")]
        [InlineData("<DP>")]
        [InlineData("<DQ>")]
        [InlineData("<InverseQ>")]
        public void Every_private_key_element_makes_a_key_unacceptable(string privateElement)
        {
            // One case per element named in the rule, so dropping any single check from
            // the guard fails a test. Expected FALSE for each.
            string publicKey = Vector("public-key.xml");
            string poisoned = publicKey.Replace("</RSAKeyValue>", privateElement + "x</" + privateElement.Trim('<', '>') + "></RSAKeyValue>");

            Assert.False(LicenseSignatureValidationHandler.IsPublicOnlyKey(poisoned));
        }

        [Fact]
        public void A_genuinely_public_key_is_accepted_by_the_private_material_guard()
        {
            // The companion to the theory above: the guard must not reject a normal key.
            // Expected TRUE — public-key.xml has only <Modulus> and <Exponent>.
            Assert.True(LicenseSignatureValidationHandler.IsPublicOnlyKey(Vector("public-key.xml")));
        }

        [Fact]
        public void An_empty_public_key_is_refused()
        {
            // Expected FALSE. Without this, a consumer who never set PublicKey would fall
            // through to whatever CheckSignature does with a null key.
            Assert.False(Verify(Vector("valid-license.xml"), string.Empty));
        }

        [Fact]
        public void A_document_carrying_two_signature_elements_is_refused()
        {
            // Signature wrapping: an attacker appends a second Signature over content they
            // control, hoping the verifier picks theirs. The rule is "exactly one".
            // Expected FALSE even though the FIRST signature is genuine.
            var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
            document.LoadXml(Vector("valid-license.xml"));

            var firstSignature = document.GetElementsByTagName("Signature")[0];
            document.DocumentElement.AppendChild(firstSignature.CloneNode(true));

            Assert.False(Verify(document.OuterXml, Vector("public-key.xml")));
        }

        // ---- Structural facts about the interop format ------------------------------

        [Theory]
        [InlineData("CanonicalizationMethod", C14N)]
        [InlineData("SignatureMethod", RsaSha256)]
        [InlineData("DigestMethod", Sha256)]
        [InlineData("Transform", EnvelopedSignature)]
        public void The_vector_uses_the_algorithms_the_licence_server_emits(string elementName, string expectedAlgorithm)
        {
            // These four URIs are the contract between the server's signer and this
            // verifier. If a future vector is regenerated with different algorithms, the
            // known-answer test above would still pass while real server files failed —
            // so pin the algorithms independently.
            var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
            document.LoadXml(Vector("valid-license.xml"));

            var element = document.GetElementsByTagName(elementName)[0];
            Assert.NotNull(element);
            Assert.Equal(expectedAlgorithm, element.Attributes["Algorithm"].Value);
        }

        [Fact]
        public void The_signed_reference_covers_the_whole_document()
        {
            // Reference URI="" means "the document itself". A non-empty URI would mean the
            // signature covered only a fragment, leaving the rest unprotected.
            var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
            document.LoadXml(Vector("valid-license.xml"));

            var reference = document.GetElementsByTagName("Reference")[0];
            Assert.Equal(string.Empty, reference.Attributes["URI"].Value);
        }

        // ---- The reason the package version is pinned where it is --------------------

        [Fact]
        public void The_resolved_crypto_library_is_past_the_advisory_affected_range()
        {
            // GHSA-23rf-6693-g89p (and four sibling advisories) affect
            // System.Security.Cryptography.Xml 9.0.0 through 9.0.17. Autodesk's Black Duck
            // scan rejected the App Store submission over exactly this. Anything below
            // 10.0.0.0 must fail here rather than reach a customer.
            var version = typeof(System.Security.Cryptography.Xml.SignedXml).Assembly.GetName().Version;

            Assert.True(version.Major >= 10,
                "System.Security.Cryptography.Xml resolved to " + version +
                "; versions below 10.0.0.0 carry the advisories that failed the store scan.");
        }
    }
}
