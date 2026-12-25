using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

using RentalsNet.App_GlobalResources;

namespace RentalsNet.Models
{
    public class NewReservation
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
        //[DisplayFormat(DataFormatString = "{0:N2}")]
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.ConfirmTotal))]
        public decimal Amount { get; set; }
        [Required(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = nameof(DataResources.DataFieldRequired))]
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.Persons))]
        public short Person { get; set; }
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.Children))]
        //       [ChildrenLessThan("Person", ErrorMessageResourceType = typeof(Resources.Resources), ErrorMessageResourceName = nameof(Resources.Resources.Unaccompanied))]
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
        public int HouseId { get; set; }
        [Display(Name = "Tel (optional)")]
        public string tel { get; set; }
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.ComingFrom))]
        public int CountryId { get; set; }
        public string ReservationType { get; set; }
        public int? GuestId { get; set; }
        public bool IsRecurring { get; set; } = false;
        //[DisplayFormat(DataFormatString = "{0:N2}")]
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.RecurringAdvance))]
        public decimal? RecurringAdvance { get; set; }
        //[DisplayFormat(DataFormatString = "{0:N2}")]
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.RecurringBalance))]
        public decimal? RecurringBalance { get; set; }
        [DisplayFormat(DataFormatString = "{0:d}", ApplyFormatInEditMode = true)]
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.BalanceDate))]
        public DateTime? PaymentDate { get; set; }
        [Display(ResourceType = typeof(DataResources), Name = nameof(DataResources.AcceptRecurring))]
        public bool AcceptRecurring { get; set; } = false;
        public bool IsInstallments { get; set; } = false;
        public int Installments { get; set; } = 0;
        public NewReservation() { }
    }

    public class PaymentsModel
    {
        public List<RentalCardSentData> SentDatas { get; set; }
    }

    public class ThirdParty
    {
        public string FacebookId { get; set; }
        public string FacebookSecret { get; set; }
        public string Facebook { get; set; }
        public string GoogleId { get; set; }
        public string GoogleSecret { get; set; }
        public string Google { get; set; }
        public string GoogleLink { get; set; }
        public string MicrosoftId { get; set; }
        public string MicrosoftSecret { get; set; }
        public string Addthis { get; set; }
        public string Viva { get; set; }
        public string Cardlink { get; set; }
        //public ThirdParty() { }
    }

    public class DivData
    {
        public int Id { get; set; }
        public int? Parentid { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Text { get; set; }
        public string Viewtitle { get; set; }
        public string Html { get; set; }
    }

    public class DivisionItems
    {
        [Key]
        public int DivId { get; set; }
        public string Name { get; set; }
        public int FileType { get; set; }
        public int? Parent { get; set; }
        public string htmlStyle { get; set; }
        public string Reference { get; set; }
        public string FilePath { get; set; }
        public string IconPath { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Text { get; set; }
        public bool IsMain { get; set; }
        public bool IsFooter { get; set; }
        public int Indx { get; set; }
        public short DisplayOrder { get; set; }
        public DivisionItems() { }
    }

    public class DivisionEditModel
    {
        public RentalDivisions divisions { get; set; }
        public List<RentalGlobalization> globalization { get; set; }
        public DivisionEditModel()
        { }
    }

    public class LayoutViewModel
    {
        public RentalHouses houseData { get; set; }
        //public ThirdParty thirdParty { get; set; }
        public string FacebookId { get; set; }
        public string Google { get; set; }
        public List<GalleryPhotos> galleryPhotos { get; set; }
        public GalleryPhotos currentPhoto { get; set; } = null;
        public List<DivisionItems> divisions { get; set; }
        public FooterViewModel footerData { get; set; }
    }

    public class HomeViewModel
    {
        public RentalHouses houseData { get; set; }
        public List<DivisionItems> divisionContents { get; set; }
        //public List<GalleryPhotos> galleryPhotos { get; set; }
        public List<OtherRentals> otherRentals { get; set; }
        public List<DivisionItems> divisions { get; set; }
        public ReviewsFeat reviews { get; set; }
        public bool Offers { get; set; }
    }

    public class FooterViewModel
    {
        public List<DivisionItems> divisionContents { get; set; }
        public List<RentalAwards> awards { get; set; }
        public RentalHouses houseData { get; set; }
        public string awardmain { get; set; }
        public ContactFormModel contactForm { get; set; }
        public List<RentalThirdPartyData> rentalThirdParties { get; set; }
    }

    public class BookViewModel
    {
        public double lastday { get; set; }
        public string events { get; set; }
        public List<RentalPrice> offers { get; set; }
        public int mindays { get; set; }
        public int monthcount { get; set; }
        public List<DivisionItems> restdivisions { get; set; }
        public NewReservation newReservation { get; set; }
        public ReviewsFeat reviews { get; set; }

    }

    public class MainViewModel
    {
        public DivData divData { get; set; }
        public List<DivisionItems> divisionContents { get; set; }
        public List<DivisionItems> restdivisions { get; set; }
        public ServiceFormModel serviceForm { get; set; }
    }

    public class PageViewModel
    {
        public DivData divData { get; set; }
        public List<GalleryPhotos> photos { get; set; }
        public List<DivisionItems> restdivisions { get; set; }
        public List<KeimenaList> keimena { get; set; }
        public List<RentalSuggestions> suggestions { get; set; }
        public featuredImage featuredImage { get; set; }
    }

    public class featuredImage
    {
        public string imageUrl { get; set; }
        public string imageTitle { get; set; }
        public string imageText { get; set; }
    }

    public class GalleryPhotos
    {
        public int PhotoId { get; set; }
        public int DivId { get; set; }
        public int FileTypeId { get; set; }
        public string ImagePath { get; set; }
        public string Title { get; set; }
        public string Text { get; set; }
        public short? DispOrder { get; set; }
        public GalleryPhotos() { }
    }

    public class PhotosEditModel
    {
        public RentalPhotos photos { get; set; }
        public List<RentalGlobalization> globalization { get; set; }
        public HttpPostedFileBase ImageFile { get; set; }
        public PhotosEditModel()
        { }
    }

    public class KeimenaList
    {
        public int KeimId { get; set; }
        public int DivId { get; set; }
        public int FileTypeId { get; set; }
        public string IconPath { get; set; }
        public string Text { get; set; }
        public string liClass { get; set; }
        public string uClass { get; set; }
        public KeimenaList() { }
    }

    public class KeimenaEditModel
    {
        public RentalKeimena keimena { get; set; }
        public List<RentalGlobalization> globalization { get; set; }
        public KeimenaEditModel()
        { }
    }

    public class ValidPayments
    {
        public int PaymentId { get; set; }
        public string Name { get; set; }
        public ValidPayments() { }
    }

    public class OtherRentals
    {
        public string website { get; set; }
        public string rname { get; set; }
        public string address { get; set; }
        public string photo { get; set; }
        public string url { get; set; }
        public OtherRentals() { }
    }

    public class ContactFormModel
    {
        [Required(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataFieldRequired")]
        [StringLength(50, ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataStringInvalid", MinimumLength = 3)]
        [Display(ResourceType = typeof(DataResources), Name = "DataName")]
        public string SenderName { get; set; }
        [Required(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataFieldRequired")]
        [EmailAddress(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataEmailWrong")]
        [RegularExpression(@"^[^@\s]+@[^@\s]+(\.[^@\s]+)+$", ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataEmailInvalid")]
        [Display(ResourceType = typeof(DataResources), Name = "DataEmail")]
        public string SenderEmail { get; set; }
        [Required(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataFieldRequired")]
        [Display(ResourceType = typeof(DataResources), Name = "DataMessage")]
        [StringLength(200, ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataStringInvalid", MinimumLength = 10)]
        public string Message { get; set; }
    }

    public class ServiceFormModel
    {
        [Required(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataFieldRequired")]
        [EmailAddress(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataEmailWrong")]
        [RegularExpression(@"^[^@\s]+@[^@\s]+(\.[^@\s]+)+$", ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataEmailInvalid")]
        [Display(ResourceType = typeof(DataResources), Name = "DataEmail")]
        public string RequestEmail { get; set; }

        [Required(ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataChooseOneService")]
        [MinLength(5, ErrorMessageResourceType = typeof(DataResources), ErrorMessageResourceName = "DataChooseOneService")]
        [Display(ResourceType = typeof(DataResources), Name = "DataServiceRequest")]
        public string RequestServices { get; set; }
        public IEnumerable<DivisionItems> Services { get; set; } = Enumerable.Empty<DivisionItems>();
    }

    public class ServiceEditModel
    {
        public RentalServiceList service { get; set; }
        public List<RentalGlobalization> globalization { get; set; }
        public ServiceEditModel()
        { }
    }

    public class LangModel
    {
        public int CurrentId { get; set; }
        public string CurrentIcon { get; set; }
        public string CurrentName { get; set; }
        public List<RentalLanguage> languages { get; set; }
        public LangModel()
        { }
    }

    public class ReviewsFeat
    {
        public List<RentalReviews> reviewsList { get; set; }
        public RentalReviews feature { get; set; }

        public int countRevs { get; set; }
        public ReviewsFeat() { }
    }

    public class IcalImports
    {
        public int HouseId { get; set; }
        public int MediaId { get; set; }
        public DateTime Dstart { get; set; }
        public DateTime Dend { get; set; }
        public string Uids { get; set; }
        public bool Cancelled { get; set; }
        public string Summary { get; set; }
        public IcalImports() { }
    }

    public class VivaModel
    {
        public int amount { get; set; }
        public string customerTrns { get; set; }
        public VivaCustomerData customer { get; set; }
        public bool preauth { get; set; }
        public bool allowRecurring { get; set; }
        public int? maxInstallments { get; set; }
        public bool forceMaxInstallments { get; set; }
        public bool paymentNotification { get; set; }
        public string sourceCode { get; set; }
        public string merchantTrns { get; set; }
        public decimal tipAmount { get; set; }
        public bool disableExactAmount { get; set; }
        public bool disableCash { get; set; }
        public bool disableWallet { get; set; }
        public VivaModel() { }
    }

    public class VivaCustomerData
    {
        public string email { get; set; }
        public string fullName { get; set; }
        public string phone { get; set; }
        public string countryCode { get; set; }
        public string requestLang { get; set; }

        public VivaCustomerData() { }
    }

    public class CardDatas
    {
        public decimal Amount { get; set; }
        public int PaymnentId { get; set; }
        public string OrderId { get; set; }
        public string Mid { get; set; }
        public string PathUrl { get; set; }
        public CardDatas() { }
    }
    public class photosIndexView
    {
        public RentalPhotos photos { get; set; }
        public string title { get; set; }
    }

    public enum ReserveAction { Confirm = 0, Balance = 1, ConfirmService = 2 }

}