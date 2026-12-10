using System;
using System.ServiceModel;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Gov.Lclb.Cllb.Interfaces
{
    public class BCeIDBusinessQuery
    {
        private string svcid;
        private string user;
        private string password;
        private string url;
        private readonly ILogger logger;

        //private static readonly HttpClient client = new HttpClient();

        public BCeIDBusinessQuery(string svcid, string user, string password, string url, ILogger logger = null)
        {
            this.svcid = svcid;
            this.user = user;
            this.password = password;
            this.url = url;
            this.logger = logger;
        }

        public string NormalizeGuid(string guid)
        {
            return guid.ToUpper().Replace("-", "");
        }

        public async Task<BCeIDBusiness> ProcessBusinessQuery(string guid)
        {
            if (String.IsNullOrEmpty(url))
            {
                return null;
            }

            // create the SOAP client
            //var binding = new BasicHttpBinding(BasicHttpSecurityMode.Transport);
            BasicHttpsBinding binding = new BasicHttpsBinding { MaxReceivedMessageSize = int.MaxValue };
            binding.Security.Transport.ClientCredentialType = HttpClientCredentialType.Basic;
            binding.CloseTimeout = new TimeSpan(0, 10, 0);
            EndpointAddress address = new EndpointAddress(url);
            var client = new BCeIDServiceSoapClient(binding, address);

            client.ClientCredentials.UserName.UserName = user;
            client.ClientCredentials.UserName.Password = password;

            var n_guid = NormalizeGuid(guid);

            // SOAP request and parameters
            var myparams = new AccountDetailRequest();
            myparams.onlineServiceId = svcid;
            myparams.requesterUserGuid = n_guid;
            myparams.requesterAccountTypeCode = BCeIDAccountTypeCode.Business;
            myparams.userGuid = n_guid;
            myparams.accountTypeCode = BCeIDAccountTypeCode.Business;

            try
            {
                var response = await client.getAccountDetailAsync(myparams);

                if (response.code == ResponseCode.Success)
                {
                    var business = new BCeIDBusiness();
                    BCeIDAccount account = response.account;

                    business.contactEmail = account.contact.email.value;
                    business.contactPhone = account.contact.telephone.value;

                    business.individualFirstname = account.individualIdentity.name.firstname.value;
                    business.individualMiddlename = account.individualIdentity.name.middleName.value;
                    business.individualOtherMiddlename = account.individualIdentity.name.otherMiddleName.value;
                    business.individualSurname = account.individualIdentity.name.surname.value;

                    business.businessTypeName = account.business.type.name;
                    business.businessTypeDescription = account.business.type.description;
                    business.businessTypeCode = account.business.type.code.ToString();
                    business.businessTypeOther = account.business.businessTypeOther.value;
                    business.legalName = account.business.legalName.value;
                    business.businessNumber = account.business.businessNumber.value;
                    business.incorporationNumber = account.business.incorporationNumber.value;
                    business.jurisdictionOfIncorporation = account.business.jurisdictionOfIncorporation.value;
                    business.addressLine1 = account.business.address.addressLine1.value;
                    business.addressLine2 = account.business.address.addressLine2.value;
                    business.addressCity = account.business.address.city.value;
                    business.addressProv = account.business.address.province.value;
                    business.addressPostal = account.business.address.postal.value;
                    business.addressCountry = account.business.address.country.value;

                    return business;
                }

                logger?.LogInformation("BCeID {Query} lookup did not succeed: response code {ResponseCode}.", nameof(ProcessBusinessQuery), response.code);
            }
            catch (Exception ex)
            {
                // ignore errors and just return null
                logger?.LogWarning(ex, "BCeID {Query} lookup failed.", nameof(ProcessBusinessQuery));
            }

            return null;
        }

        public async Task<BCeIDBasic> ProcessBasicQuery(string guid)
        {
            if (String.IsNullOrEmpty(url))
            {
                return null;
            }

            // create the SOAP client
            //var binding = new BasicHttpBinding(BasicHttpSecurityMode.Transport);
            BasicHttpsBinding binding = new BasicHttpsBinding { MaxReceivedMessageSize = int.MaxValue };
            binding.Security.Transport.ClientCredentialType = HttpClientCredentialType.Basic;
            binding.CloseTimeout = new TimeSpan(0, 10, 0);
            EndpointAddress address = new EndpointAddress(url);
            var client = new BCeIDServiceSoapClient(binding, address);

            client.ClientCredentials.UserName.UserName = user;
            client.ClientCredentials.UserName.Password = password;

            var n_guid = NormalizeGuid(guid);

            // SOAP request and parameters
            var myparams = new AccountDetailRequest();
            myparams.onlineServiceId = svcid;
            myparams.requesterUserGuid = n_guid;
            myparams.requesterAccountTypeCode = BCeIDAccountTypeCode.Individual;
            myparams.userGuid = n_guid;
            myparams.accountTypeCode = BCeIDAccountTypeCode.Individual;

            try
            {
                var response = await client.getAccountDetailAsync(myparams);

                if (response.code == ResponseCode.Success)
                {
                    var basic = new BCeIDBasic();
                    BCeIDAccount account = response.account;

                    basic.contactEmail = account.contact.email.value;
                    basic.contactPhone = account.contact.telephone.value;

                    basic.individualFirstname = account.individualIdentity.name.firstname.value;
                    basic.individualMiddlename = account.individualIdentity.name.middleName.value;
                    basic.individualOtherMiddlename = account.individualIdentity.name.otherMiddleName.value;
                    basic.individualSurname = account.individualIdentity.name.surname.value;

                    //Should not Apply for Basic
                    /*business.businessTypeName = account.business.type.name;
                    business.businessTypeDescription = account.business.type.description;
                    business.businessTypeCode = account.business.type.code.ToString();
                    business.businessTypeOther = account.business.businessTypeOther.value;
                    business.legalName = account.business.legalName.value;
                    business.businessNumber = account.business.businessNumber.value;
                    business.incorporationNumber = account.business.incorporationNumber.value;
                    business.jurisdictionOfIncorporation = account.business.jurisdictionOfIncorporation.value;
                    business.addressLine1 = account.business.address.addressLine1.value;
                    business.addressLine2 = account.business.address.addressLine2.value;
                    business.addressCity = account.business.address.city.value;
                    business.addressProv = account.business.address.province.value;
                    business.addressPostal = account.business.address.postal.value;
                    business.addressCountry = account.business.address.country.value;*/

                    return basic;
                }

                logger?.LogInformation("BCeID {Query} lookup did not succeed: response code {ResponseCode}.", nameof(ProcessBasicQuery), response.code);
            }
            catch (Exception ex)
            {
                // ignore errors and just return null
                logger?.LogWarning(ex, "BCeID {Query} lookup failed.", nameof(ProcessBasicQuery));
            }

            return null;
        }
    }


}
