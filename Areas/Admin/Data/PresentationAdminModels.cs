using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Web.Mvc;
using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Data
{
    public sealed class PresentationSectionChoice
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public int Depth { get; set; }
        public bool UsesInfoView { get; set; }
        public bool Active { get; set; }
        public short DisplayOrder { get; set; }
    }

    public sealed class PresentationAdminIndex
    {
        public int HouseId { get; set; }
        public RentalPresentationSections Section { get; set; }
        public string Usage { get; set; }
        public int LanguageId { get; set; }
        public List<PresentationSectionChoice> Sections { get; set; }
        public List<RentalLanguage> Languages { get; set; }
        public List<RentalPresentationPhotos> Photos { get; set; }
        public List<RentalPresentationTexts> Texts { get; set; }
    }

    public sealed class PresentationDelete
    {
        public RentalPresentationSections Section { get; set; }
        public RentalPresentationTexts Text { get; set; }
        public List<RentalPresentationTexts> Block { get; set; }
        public string Usage { get; set; }
        public RentalLanguage Language { get; set; }
        public string BlockedReason { get; set; }
    }

    public sealed class PresentationSectionEdit
    {
        public int Id { get; set; }
        public int? ParentId { get; set; }
        [Required, StringLength(100)]
        public string Name { get; set; }
        [StringLength(100)]
        public string SectionView { get; set; }
        [StringLength(100)]
        public string Action { get; set; }
        [Range(0, 32767)]
        public short DisplayOrder { get; set; }
        [StringLength(100)]
        public string Icon { get; set; }
        public bool ShowOnIndex { get; set; }
        public bool MainMenu { get; set; }
        public bool FooterMenu { get; set; }
        public bool Active { get; set; }
        public bool IsRoot { get; set; }
        public string ReturnUsage { get; set; }
        public int MenuHouseId { get; set; }
        public int ReturnLanguageId { get; set; }
    }

    public sealed class PresentationPhotoEdit
    {
        public int Id { get; set; }
        public string PhotoSaveToken { get; set; }
        [AllowHtml] public string Title { get; set; }
        [AllowHtml] public string Text { get; set; }
        public bool TitleActive { get; set; }
        public bool TextActive { get; set; }
        public bool ConfirmAssignmentChange { get; set; }
        public int LanguageId { get; set; }
        public int SectionId { get; set; }
        [Required, StringLength(10)]
        public string Usage { get; set; }
        [StringLength(100)]
        public string Name { get; set; }
        [StringLength(300)]
        public string PhotoPath { get; set; }
        [Range(0, 1000000)]
        public int DisplayOrder { get; set; }
        public bool Active { get; set; }
        public bool Portrait { get; set; }
        public string Aspect { get; set; }
        [Range(0, 1000)]
        public int CropX { get; set; } = 500;
        [Range(0, 1000)]
        public int CropY { get; set; } = 500;
        [Range(0, 6000)]
        public int MaxWidth { get; set; }
    }

    public sealed class PresentationBlockEdit
    {
        private static readonly Dictionary<string, string> FieldLabels =
            new Dictionary<string, string>(PresentationCopy.FieldComparer)
            {
                { "Eyebrow", "Υπέρτιτλος" }, { "Title", "Τίτλος" },
                { "Text", "Κείμενο / HTML" }, { "MapUrl", "Σύνδεσμος χάρτη" }
            };

        public static string FieldLabel(string key) => FieldLabels[key];

        // Text groups use 1 for the primary group. Zero keeps its own position.
        public static int? SeriesFor(int order)
        {
            if (order == 1) return null;
            return order == 0 ? 0 : order - 1;
        }

        public static string OrderLabel(int order) => order == 1 ? "Κύρια" : "Σειρά " + SeriesFor(order);

        public int HouseId { get; set; }
        public int SectionId { get; set; }
        public int LanguageId { get; set; }
        [Required] public string Usage { get; set; }
        [Required] public string Stamp { get; set; }
        [Range(-1, 1000000)] public int OriginalOrder { get; set; }
        [Required] public bool? IsPrimary { get; set; }
        [Range(0, 999999)] public int? SeriesNumber { get; set; }
        public int? DisplayOrder
        {
            get
            {
                if (IsPrimary == true) return 1;
                return SeriesNumber == 0 ? 0 : SeriesNumber + 1;
            }
        }

        [AllowHtml] public string Eyebrow { get; set; }
        [AllowHtml] public string Title { get; set; }
        [AllowHtml] public string Body { get; set; }
        public string MapUrl { get; set; }
        public string[] Enabled { get; set; }
    }

    public sealed class PresentationTextEdit
    {
        public int Id { get; set; }
        public string TextSaveToken { get; set; }
        public bool ConfirmAssignmentChange { get; set; }
        public int SectionId { get; set; }
        [Required, StringLength(10)]
        public string Usage { get; set; }
        [Required, StringLength(20)]
        public string TextKind { get; set; }
        public int LanguageId { get; set; }
        [Required, StringLength(100)]
        public string FieldType { get; set; }
        [AllowHtml]
        public string Value { get; set; }
        [Range(0, 1000000)]
        public int DisplayOrder { get; set; }
        public bool Active { get; set; }
        public int? ItemId { get; set; }
        [StringLength(300)]
        public string ItemName { get; set; }
        [StringLength(128)]
        public string ItemClass { get; set; }
        [StringLength(500)]
        public string IconPath { get; set; }
    }

    public sealed class PresentationOrderEdit
    {
        public int Id { get; set; }
        [Range(0, 1000000)]
        public int DisplayOrder { get; set; }
        public bool Active { get; set; }
    }
}
