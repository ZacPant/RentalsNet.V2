using System;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Web.Mvc;

using RentalsNet.App_GlobalResources;

namespace RentalsNet.Models
{

    [MetadataType(typeof(RentalTemporaryMetadata))]
    public partial class RentalTemporary { }

    public class RentalTemporaryMetadata
    {
        public int Id { get; set; }
        [DisplayFormat(DataFormatString = "{0:d}", ApplyFormatInEditMode = true)]
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.CheckIn))]
        public DateTime StartDate { get; set; }
        [DisplayFormat(DataFormatString = "{0:d}", ApplyFormatInEditMode = true)]
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.CheckOut))]
        public DateTime EndDate { get; set; }
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.ConfirmNights))]
        public int? Nights { get; set; }
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.PaymentChoose))]
        public int PaymentId { get; set; }
        //[DisplayFormat(DataFormatString = "{0:N2}", ApplyFormatInEditMode = true)]
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.ConfirmTotal))]
        public decimal Amount { get; set; }
        //[DisplayFormat(DataFormatString = "{0:N2}", ApplyFormatInEditMode = true)]
        public decimal? Paid { get; set; }
        [Required(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = nameof(DataResources.DataFieldRequired))]
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.Persons))]
        public short Person { get; set; }
        public short Adults { get; set; }
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.Children))]
        //[ChildrenLessThan("Person", ErrorMessageResourceType = typeof(Resources.Resources), ErrorMessageResourceName = nameof(Resources.Resources.Unaccompanied))]
        public short? Children { get; set; }
        [Required(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataFieldRequired")]
        [StringLength(50, ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataStringInvalid", MinimumLength = 3)]
        [Display(ResourceType = typeof(DataResources), Name = "DataName")]
        public string GuestName { get; set; }
        [Required(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataFieldRequired")]
        [EmailAddress(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataEmailWrong")]
        [RegularExpression(@"^[^@\s]+@[^@\s]+(\.[^@\s]+)+$", ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataEmailInvalid")]
        [Display(ResourceType = typeof(DataResources), Name = "DataEmail")]
        public string Email { get; set; }
        public int? RepeaterId { get; set; }
        public int HouseId { get; set; }
        public string tel { get; set; }
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.ComingFrom))]
        public int CountryId { get; set; }
        public bool IsValid { get; set; }
        public int? Bookid { get; set; }
        public string ReservationType { get; set; }
        public int? GuestId { get; set; }
        public string Uid { get; set; }
    }

    [MetadataType(typeof(RentalBookTempMetadata))]
    public partial class RentalBookTemp { }

    public class RentalBookTempMetadata
    {
        public int Id { get; set; }
        public int MediaId { get; set; }
        public int StatusId { get; set; }
        [Required]
        [DisplayFormat(DataFormatString = "{0:d}", ApplyFormatInEditMode = true)]
        public DateTime StartDate { get; set; }
        [Required]
        [DisplayFormat(DataFormatString = "{0:d}", ApplyFormatInEditMode = true)]
        public DateTime EndDate { get; set; }
        public int? Nights { get; set; }
        [DefaultValue(1)]
        public int PaymentId { get; set; }
        //[DisplayFormat(DataFormatString = "{0:N2}", ApplyFormatInEditMode = true)]
        public decimal? Amount { get; set; }
        //[DisplayFormat(DataFormatString = "{0:N2}", ApplyFormatInEditMode = true)]
        public decimal? Paid { get; set; }
        [Required]
        [DefaultValue(1), Range(1, 10)]
        public short Person { get; set; }
        public short Adults { get; set; }
        [DefaultValue(0), Range(0, 6)]
        public short? Children { get; set; }
        [DefaultValue(true)]
        public bool Active { get; set; }
        public bool Confirmed { get; set; }
        public int GuestId { get; set; }
        [DefaultValue(true)]
        public bool SendEmail { get; set; }
        public int HouseId { get; set; }
        public string Refer { get; set; }
        public int? EmlSent { get; set; }
        public string Details { get; set; }

    }

    [MetadataType(typeof(RentalServicesMetadata))]
    public partial class RentalServices { }

    public class RentalServicesMetadata
    {
        public int Id { get; set; }
        public int MediaId { get; set; }
        public int StatusId { get; set; }
        [DisplayFormat(DataFormatString = "{0:d}", ApplyFormatInEditMode = true)]
        public DateTime StartDate { get; set; }
        [DisplayFormat(DataFormatString = "{0:d}", ApplyFormatInEditMode = true)]
        public DateTime EndDate { get; set; }
        public int ServiceId { get; set; }
        [AllowHtml]
        public string Notes { get; set; }
        public int PaymentId { get; set; }
        //[DisplayFormat(DataFormatString = "{0:N2}", ApplyFormatInEditMode = true)]
        public decimal? Amount { get; set; }
        //[DisplayFormat(DataFormatString = "{0:N2}", ApplyFormatInEditMode = true)]
        public decimal? Paid { get; set; }
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.Persons))]
        public short Person { get; set; }
        public short Adults { get; set; }
        public short? Children { get; set; }
        public bool Active { get; set; }
        public bool Confirmed { get; set; }
        public int GuestId { get; set; }
        public bool SendEmail { get; set; }
        public int House { get; set; }
        public int? Refer { get; set; }
        public int? EmlSent { get; set; }
        public int? BookId { get; set; }

    }

    [MetadataType(typeof(RentalPriceMetadata))]
    public partial class RentalPrice { }
    public class RentalPriceMetadata
    {
        public int Id { get; set; }
        public int? WeekNo { get; set; }
        [DisplayFormat(DataFormatString = "{0:d}", ApplyFormatInEditMode = true)]
        public DateTime? WeekStartDate { get; set; }
        [DisplayFormat(DataFormatString = "{0:d}", ApplyFormatInEditMode = true)]
        public DateTime? WeekEndDate { get; set; }
        //[DisplayFormat(DataFormatString = "{0:N2}", ApplyFormatInEditMode = true)]
        public decimal? WeekDays { get; set; }
        //[DisplayFormat(DataFormatString = "{0:N2}", ApplyFormatInEditMode = true)]
        public decimal? WeekEnds { get; set; }
        public decimal? Discount { get; set; }
        public decimal? Offer { get; set; }
        public string Years { get; set; }
        //[DisplayFormat(DataFormatString = "{0:N2}", ApplyFormatInEditMode = true)]
        public decimal? BoWdays { get; set; }
        //[DisplayFormat(DataFormatString = "{0:N2}", ApplyFormatInEditMode = true)]
        public decimal? BoWends { get; set; }
        public int HouseId { get; set; }
        public bool Blocked { get; set; }
    }

    [MetadataType(typeof(RentalOffersMetadata))]
    public partial class RentalOffers { }
    public class RentalOffersMetadata
    {
        public int OfferId { get; set; }
        public string OfferTitle { get; set; }
        [AllowHtml]
        public string OfferText { get; set; }
        [DisplayFormat(DataFormatString = "{0:d}", ApplyFormatInEditMode = true)]
        public DateTime OfferStartDate { get; set; }
        [AllowHtml]
        public string OfferDescription { get; set; }
        public int HouseId { get; set; }
        [DisplayFormat(DataFormatString = "{0:d}", ApplyFormatInEditMode = true)]
        public DateTime OfferEndDate { get; set; }
    }

    [MetadataType(typeof(RentalGuestMetadata))]
    public partial class RentalGuest { }
    public class RentalGuestMetadata
    {
        public int GuestId { get; set; }
        [Required]
        public string Name { get; set; }
        [DisplayName("Phone"), DataType(DataType.PhoneNumber)]
        public string tel1 { get; set; }
        [DisplayName("Phone2"), DataType(DataType.PhoneNumber)]
        public string tel2 { get; set; }
        [Required(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataFieldRequired")]
        [EmailAddress(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataEmailWrong")]
        [RegularExpression(@"^[^@\s]+@[^@\s]+(\.[^@\s]+)+$", ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataEmailInvalid")]
        public string Email { get; set; }
        [EmailAddress(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataEmailWrong")]
        [RegularExpression(@"^[^@\s]+@[^@\s]+(\.[^@\s]+)+$", ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataEmailInvalid")]
        public string Email2 { get; set; }
        [DisplayName("Country"), DefaultValue(37)]
        public int CountryId { get; set; }
        public string Address { get; set; }
        public string Notes { get; set; }
        [DefaultValue(true)]
        public bool AcceptsEmail { get; set; }
        public int Language { get; set; }
        public byte[] Contents { get; set; }
        public string PhotoPath { get; set; }

    }

    [MetadataType(typeof(RentalDivisionsMetadata))]
    public partial class RentalDivisions { }
    public class RentalDivisionsMetadata
    {
        public int Id { get; set; }
        [Required(ErrorMessage = "Test error")]
        public string Name { get; set; }
        public int FileTypeId { get; set; }
        public bool Active { get; set; }
        public int Parent { get; set; }
        public string Refer { get; set; }
        public string Icon { get; set; }
        public string HtmlStyle { get; set; }
        public short? DisplayOrder { get; set; }
        public string FilePath { get; set; }
        public bool HasCategories { get; set; }
        [DefaultValue(false)]
        public bool MainMenu { get; set; }
        public bool FooterMenu { get; set; }
    }

    [MetadataType(typeof(RentalKeimenaMetadata))]
    public partial class RentalKeimena { }
    public class RentalKeimenaMetadata
    {
        public int Id { get; set; }
        public string Refer { get; set; }
        public string Icon { get; set; }
        [DefaultValue(0)]
        public short? DisplayOrder { get; set; }
        [DefaultValue(true)]
        public bool Active { get; set; }
        public int DivId { get; set; }
        public string Name { get; set; }
        public int HouseId { get; set; }
        [DefaultValue(5)]
        public int FileTypeId { get; set; }
        [DefaultValue("3")]
        public string uClass { get; set; }

    }

    [MetadataType(typeof(RentalPhotosMetadata))]
    public partial class RentalPhotos { }
    public class RentalPhotosMetadata
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string PhotoPath { get; set; }
        public string Refer { get; set; }
        public int DivId { get; set; }
        [DefaultValue(true)]
        public bool Active { get; set; }
        [DefaultValue(false)]
        public bool Main { get; set; }
        [DefaultValue(false)]
        public bool Orient { get; set; }
        [DefaultValue(false)]
        public bool Gallery { get; set; }
        public int HouseId { get; set; }
        [DefaultValue(4)]
        public int FileTypeId { get; set; }
        public string MimeType { get; set; }
        public byte[] Contents { get; set; }
        public string ContentType { get; set; }
        public short? DisplayOrder { get; set; }

    }

    [MetadataType(typeof(RentalGlobalizationMetadata))]
    public partial class RentalGlobalization { }
    public class RentalGlobalizationMetadata
    {
        public int Id { get; set; }
        public string FieldType { get; set; }
        public string FileName { get; set; }
        [AllowHtml]
        public string Value { get; set; }
        public int LanguageId { get; set; }
        public int EntityId { get; set; }
        public int HouseId { get; set; }
        public int? FileId { get; set; }

    }

    [MetadataType(typeof(RentalHousesMetadata))]
    public partial class RentalHouses { }
    public class RentalHousesMetadata
    {
        public int HouseId { get; set; }
        public string Name { get; set; }
        public string Address { get; set; }
        public string Website { get; set; }
        public string Google { get; set; }
        public string Coordinates { get; set; }
        public string Email { get; set; }
        public string Logo { get; set; }
        [AllowHtml]
        public string HtmlLogo { get; set; }
        public string Mite { get; set; }
        public string ContactMap { get; set; }
        public string ReviewPic { get; set; }
        public string BackgroundPic { get; set; }
        public short? MinDays { get; set; }
        public string ServerPath { get; set; }
    }

    [MetadataType(typeof(RentalReviewsMetadata))]
    public partial class RentalReviews { }
    public class RentalReviewsMetadata
    {
        public int ReviewId { get; set; }
        [Required(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataFieldRequired")]
        [Display(ResourceType = typeof(DataResources), Name = "DataReviewComment")]
        [AllowHtml]
        public string Comment { get; set; }
        public DateTime ComDate { get; set; }
        public int MediaId { get; set; }
        public int GuestId { get; set; }
        public bool Active { get; set; }
        [Display(ResourceType = typeof(DataResources), Name = "DataName")]
        public string GuestName { get; set; }
        [Required(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataFieldRequired")]
        public string Rating { get; set; }
        public int BookId { get; set; }
        public int HouseId { get; set; }
        public string Refer { get; set; }
    }

    [MetadataType(typeof(RentalMediaMetadata))]
    public partial class RentalMedia { }
    public class RentalMediaMetadata
    {
        public int MediaId { get; set; }
        public string Name { get; set; }
        public decimal? Commision { get; set; }
        public bool SendEmail { get; set; }
        public bool UpdateCalendar { get; set; }
        public int? HouseId { get; set; }
        public string iCal { get; set; }
        public bool SyncIcal { get; set; }
    }
}