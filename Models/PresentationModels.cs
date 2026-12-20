using System.Collections.Generic;

namespace RentalsNet.Models
{
    public sealed class PresentationHome
    {
        public int HouseId { get; set; }
        public string Name { get; set; }
        public string Address { get; set; }
        public string Website { get; set; }
        public string LogoUrl { get; set; }
        public string MetaTitle { get; set; }
        public string MetaDescription { get; set; }
        public int? Capacity { get; set; }
        public PresentationPhoto Hero { get; set; }
        public List<PresentationSection> Intro { get; set; } = new List<PresentationSection>();
        public List<PresentationSection> Sections { get; set; } = new List<PresentationSection>();
        public List<PresentationPhoto> Gallery { get; set; } = new List<PresentationPhoto>();
        public PresentationReview Review { get; set; }
        public int ReviewCount { get; set; }
    }

    public sealed class PresentationSection
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Text { get; set; }
        public string ImageUrl { get; set; }

        public string Anchor => "section-" + Id;

        public string Heading =>
            !string.IsNullOrWhiteSpace(Description) ? Description :
            !string.IsNullOrWhiteSpace(Title) ? Title : Name;

        public List<PresentationPhoto> Photos { get; set; } = new List<PresentationPhoto>();
        public List<PresentationSection> Children { get; set; } = new List<PresentationSection>();
        public List<string> PublicDetails { get; set; } = new List<string>();
    }

    public sealed class PresentationPhoto
    {
        public int Id { get; set; }
        public int DivisionId { get; set; }
        public string Url { get; set; }
        public string Alt { get; set; }
        public bool Portrait { get; set; }
        public bool Main { get; set; }
        public bool Gallery { get; set; }
        public short? DisplayOrder { get; set; }
    }

    public sealed class PresentationReview
    {
        public string Comment { get; set; }
        public string GuestName { get; set; }
    }

    public sealed class DesignPreviewModel
    {
        public PresentationHome Home { get; set; }
        public string Template { get; set; }
        public string Language { get; set; }
    }
}