namespace Gov.Lclb.Cllb.Public.ViewModels
{
    public class SepCity
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool? IsPreview { get; set; }
        public string PoliceJurisdictionName { get; set; }
        public string LGINName { get; set; }
        /// <summary>
        /// Human-readable label, in the format "Timezone Name (ABBR)"
        /// eg Victoria: Pacific Time (PCT)
        /// </summary>
        public string TimeZoneLabel { get; set; }
        public decimal? TimeZoneOffset { get; set; }
    }
}
