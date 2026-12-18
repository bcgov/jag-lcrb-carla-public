using System;
using System.Runtime.Serialization;
using System.Text.Json.Serialization;
using Newtonsoft.Json.Converters;

namespace Gov.Lclb.Cllb.Public.ViewModels
{
    public static class ApplicationTypeNames
    {
        public const string TiedHouseExemption = "Tied House Exemption Application";

        /// <summary>
        /// Mirrors ApplicationTypeNames.ApplicationToTransitionToLiquorPrimaryLicence in
        /// ClientApp/src/app/models/application-type.model.ts.
        /// </summary>
        public const string ApplicationToTransitionToLiquorPrimaryLicence = "Application to Transition to Liquor Primary Licence";
    }
}
