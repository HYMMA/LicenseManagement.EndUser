using System;

namespace LicenseManagement.EndUser.Exceptions
{
    /// <summary>
    /// The license was issued by the license server's TEST mode (LiveMode false) and these
    /// <see cref="PublisherPreferences"/> do not accept test-mode licenses
    /// (<see cref="PublisherPreferences.AllowTestModeLicenses"/>). Nothing was written to the
    /// license folder.
    /// </summary>
    [Serializable]
    public class TestModeLicenseException : Exception
    {
        /// <summary>The end-user message.</summary>
        public const string DefaultMessage =
            "This is a test-mode license (from the license server's sandbox). This version of the app accepts live licenses only.";

        public TestModeLicenseException() : base(DefaultMessage) { }
        public TestModeLicenseException(string message) : base(message) { }
        public TestModeLicenseException(string message, Exception inner) : base(message, inner) { }
        protected TestModeLicenseException(
          System.Runtime.Serialization.SerializationInfo info,
          System.Runtime.Serialization.StreamingContext context) : base(info, context) { }
    }
}
