using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Google.Protobuf;
using Gov.Lclb.Cllb.Interfaces;
using Gov.Lclb.Cllb.Public.Controllers;
using Gov.Lclb.Cllb.Public.Test.Helpers;
using Gov.Lclb.Cllb.Services.FileManager;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Xrm.Sdk;
using Moq;
using Xunit;
using FileSystemItem = Gov.Lclb.Cllb.Services.FileManager.FileSystemItem;
using static Gov.Lclb.Cllb.Services.FileManager.FileManager;

namespace Gov.Lclb.Cllb.Public.Test
{
    public class LicenceEventAuthorizationTests
    {
        [Theory]
        [InlineData(false, "Catered event / reception_123")]
        [InlineData(true, "Catered event - reception_123")]
        public async Task CateringAuthorizationLinksEventDocuments(bool pdfAlreadyExists, string resolvedFolderName)
        {
            const string template = "catering_event_authorization";
            const string documentName = "EventAuthorization__test-hash.pdf";
            const string folderName = "Catered event - reception_123";
            var pdf = new byte[] { 1, 2, 3 };
            var eventId = Guid.NewGuid().ToString();
            var licenceId = Guid.NewGuid();
            var accountId = Guid.NewGuid();
            var dataverse = new MockDataverseClientBuilder().WithAccount(accountId, "Licensee").Mock;

            dataverse.Setup(client => client.GetEventByIdAsync(eventId, default)).ReturnsAsync(new adoxio_event
            {
                adoxio_EventCategory = adoxio_event_adoxio_eventcategory.Catering,
                adoxio_Licence = new EntityReference(adoxio_licences.EntityLogicalName, licenceId)
            });
            dataverse.Setup(client => client.GetLicenceByIdAsync(licenceId.ToString(), default)).ReturnsAsync(new adoxio_licences
            {
                adoxio_licencesId = licenceId,
                adoxio_Licencee = new EntityReference("account", accountId)
            });
            dataverse.Setup(client => client.GetTermsConditionsByEventIdAsync(eventId, default))
                .ReturnsAsync(Array.Empty<adoxio_applicationtermsconditionslimitation>());
            dataverse.Setup(client => client.GetFolderNameAsync("event", eventId, default)).ReturnsAsync(resolvedFolderName);

            var pdfService = new Mock<IPdfService>();
            pdfService.Setup(service => service.GetPdf(It.IsAny<Dictionary<string, string>>(), template)).ReturnsAsync(pdf);
            pdfService.Setup(service => service.GetPdfHash(It.IsAny<Dictionary<string, string>>(), template)).ReturnsAsync("test-hash");

            var files = new FolderFilesReply { ResultStatus = ResultStatus.Success };
            if (pdfAlreadyExists)
            {
                files.Files.Add(new FileSystemItem { Name = documentName });
            }

            var fileManager = new Mock<FileManagerClient>();
            fileManager.Setup(client => client.GetTruncatedFilename(It.IsAny<TruncatedFilenameRequest>(), null, null, default))
                .Returns(new TruncatedFilenameReply { ResultStatus = ResultStatus.Success, FileName = documentName });
            fileManager.Setup(client => client.FolderFiles(It.Is<FolderFilesRequest>(request =>
                request.EntityId == eventId && request.EntityName == "event" && request.FolderName == folderName),
                null, null, default)).Returns(files);
            fileManager.Setup(client => client.UploadFile(It.IsAny<UploadFileRequest>(), null, null, default))
                .Returns(new UploadFileReply { ResultStatus = ResultStatus.Success, FileName = documentName });

            var session = new Mock<ISession>();
            var userSettings = ByteString.CopyFromUtf8($@"{{""AccountId"":""{accountId}""}}").ToByteArray();
            session.Setup(value => value.TryGetValue("UserSettings", out userSettings)).Returns(true);
            var context = new HttpContextAccessor { HttpContext = new DefaultHttpContext { Session = session.Object } };
            var controller = new LicenceEventsController(null, context, NullLoggerFactory.Instance, dataverse.Object,
                pdfService.Object, fileManager.Object);

            var result = Assert.IsType<FileContentResult>(await controller.GetAuthorizationPdf(eventId));

            Assert.Equal(pdf, result.FileContents);
            Assert.Equal("application/pdf", result.ContentType);
            Assert.Equal("authorization.pdf", result.FileDownloadName);
            dataverse.Verify(client => client.CreateEntitySharePointDocumentLocationAsync(
                "event", eventId, folderName, folderName, It.IsAny<CancellationToken>()), Times.Once);
            fileManager.Verify(client => client.UploadFile(It.IsAny<UploadFileRequest>(), null, null, default),
                pdfAlreadyExists ? Times.Never() : Times.Once());
            if (!pdfAlreadyExists)
            {
                fileManager.Verify(client => client.UploadFile(It.Is<UploadFileRequest>(request =>
                    request.EntityName == "event" && request.FolderName == folderName && request.FileName == documentName
                    && request.ContentType == "application/pdf" && request.Data.Equals(ByteString.CopyFrom(pdf))),
                    null, null, default), Times.Once);
            }
        }
    }
}
