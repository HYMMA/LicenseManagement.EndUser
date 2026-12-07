using LicenseManagement.EndUser.License;
using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;

namespace LicenseManagement.EndUser.Models
{
    [XmlType("License")]
    public class LicenseModel : DbModelWithDate
    {
        ProductModel _product;
        ReceiptModel _receipt;
        ComputerModel _computer;
        DateTime? _expires;
        string _id;

        public string Id
        {
            get => _id; set
            {
                if (_id != value)
                {
                    _id = value;
                }
            }
        }

        /// <summary>
        /// when the trial period ends for this license
        /// </summary>
        public DateTime TrialEndDate { get; set; }

        /// <summary>
        /// key-value metadata attached to this license by the publisher
        /// </summary>
        [XmlArray("Metadata")]
        [XmlArrayItem("Entry")]
        public List<MetadataEntry> Metadata { get; set; }

        public DateTime? Expires
        {
            get => _expires; set
            {
                if (_expires != value)
                {
                    _expires = value;
                }
            }
        }

        [XmlElement("Receipt")]
        public ReceiptModel Receipt
        {
            get => _receipt; set
            {
                if (_receipt != value)
                {
                    _receipt = value;
                }
            }
        }

        [XmlElement("Product")]
        public ProductModel Product
        {
            get => _product; set
            {
                if (_product != value)
                {
                    _product = value;
                }
            }
        }

        [XmlElement("Computer")]
        public ComputerModel Computer
        {
            get => _computer; set
            {
                if (_computer != value)
                {
                    _computer = value;
                }
            }
        }

        /// <summary>
        /// The license status as calculated by the server at signing time.
        /// For old license files without this field, defaults to Unknown and triggers fallback calculation.
        /// </summary>
        public LicenseStatusTitles Status { get; set; } = LicenseStatusTitles.Unknown;

        /// <summary>
        /// False for a license issued by the license server's TEST mode (sandbox), which the SDK
        /// refuses unless <see cref="PublisherPreferences.AllowTestModeLicenses"/> is set. A file
        /// without this element (older licenses) is live.
        /// </summary>
        public bool LiveMode { get; set; } = true;

        /// <summary>
        /// tool to deserialize xml to this type
        /// </summary>
        /// <param name="signedXml"></param>
        /// <returns></returns>
        /// <exception cref="Exception"></exception>
        public static LicenseModel FromXml(string signedXml)
        {
            if (string.IsNullOrEmpty(signedXml))
            {
                ArgumentNullException argumentNullException = new ArgumentNullException("signed xml was null");
                throw argumentNullException;
            }
            XmlSerializer serializer = new XmlSerializer(typeof(LicenseModel));
            object obj = null;
            using (var reader = new StringReader(signedXml))
            {
                obj = serializer.Deserialize(reader);
            }
            if (obj is LicenseModel model)
            {
                return model;
            }
            else
            {
                throw new Exception("could not parse signed xml");
            }
        }
    }
}

