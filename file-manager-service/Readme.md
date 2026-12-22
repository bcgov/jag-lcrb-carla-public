# File Manager Service

The purpose of the file manager service is to act as an interface to SharePoint.

# gRPC

The file manager service exposes a gRPC API.

See `Services/FileManagerService.cs`.

# HTTP

The file manager service exposes an HTTP API.

See `Controllers/FileManagerController.cs`.

Important: The HTTP API only exists as a wrapper around the gRPC API, which is the source of truth. This was added to make it easier for external systems to talk to the file manager service, if they didn't or couldn't make native gRPC calls.

# Running locally with Azure Blob Storage (Azurite)

Azure Blob Storage is being introduced as the replacement for SharePoint. Locally, use the [Azurite](https://learn.microsoft.com/azure/storage/common/storage-use-azurite) emulator instead of a real storage account.

## 1. Prerequisites

- .NET SDK (see `global.json`)
- Docker Desktop
- [Azure Storage Explorer](https://azure.microsoft.com/products/storage/storage-explorer/) (to browse the emulated storage)
- [Postman](https://www.postman.com/) (to call the gRPC API)

## 2. Start Azurite

Only the blob service is needed. From any terminal:

```powershell
docker run --name Azurite -p 127.0.0.1:10000:10000 -v azurite-data:/data mcr.microsoft.com/azure-storage/azurite azurite-blob --blobHost 0.0.0.0 --blobPort 10000 -l /data
```

- `azurite-data` is a Docker named volume, so no host folder has to be created first. If you prefer a host folder (e.g. `-v c:/azurite:/data`), create it beforehand if Docker reports that it cannot mount it.
- The container name `Azurite` can only be used once. To start it again later use `docker start Azurite` (add `-a` to see the logs). To start from scratch use `docker rm -f Azurite` first.
- Add `-d` to run it in the background.

## 3. Configure user secrets

`Program.cs` loads user secrets, and `appsettings.Development.json` already points at the emulator (`"ConnectionString": "UseDevelopmentStorage=true"`, container `documents`), so no Azure settings are needed in secrets.

At startup, a missing or blank `AzureBlobStorage:ContainerName` is logged as an error and defaults to `documents`. A nonblank invalid container name, a missing connection string and service URI, or invalid retry/path limits prevents startup. Configure either a connection string or an HTTPS service URI; the URI uses Azure credentials.

Create `%APPDATA%\Microsoft\UserSecrets\fe2fd249-51a1-4055-93ed-3f64fd3176a7\secrets.json` (the id is the `UserSecretsId` in `file-manager-service.csproj`), or right-click the project in VS / VS Code and choose "Manage User Secrets". At minimum the JWT settings are required, because the gRPC methods require a token (see step 6):

```json
{
  "JWT_TOKEN_KEY": "a-long-random-local-only-secret-at-least-32-chars",
  "JWT_VALID_ISSUER": "http://localhost",
  "JWT_VALID_AUDIENCE": "http://localhost"
}
```

If you only exercise the Azure-backed methods, SharePoint settings are not needed (SharePoint is only contacted when a SharePoint-backed method is called).

## 4. Create the blob container

The service expects the container named in `AzureBlobStorage:ContainerName` (`documents`) to exist. Either:

- Create it manually: open Storage Explorer, expand `Emulator & Attached` > `Storage Accounts` > `(Emulator - Default Ports) (Key)` > `Blob Containers`, right-click and choose "Create Blob Container", and name it `documents`; or
- Let the service create it: add `"AzureBlobStorage": { "EnsureContainerExists": true }` to your user secrets. This is `false` by default and should stay that way outside local development.

## 5. Run the service

```powershell
cd file-manager-service
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --no-launch-profile --urls "https://localhost:49711;http://localhost:49712"
```

`Properties/launchSettings.json` is git-ignored and not present on a clean checkout, so the environment and URLs are set explicitly above. This runs in `Development` and listens on `https://localhost:49711` and `http://localhost:49712`.

When the service is up, the console shows `Now listening on: https://localhost:49711` and `Application started. Press Ctrl+C to shut down.`. You can also open `http://localhost:49712/hc/live` (should return `200`) or `https://localhost:49711/hc/ready`.

Use the **https** URL for gRPC. The plain `http` endpoint only speaks HTTP/1.1, so gRPC (HTTP/2) calls fail on it. If the dev certificate is not trusted, run `dotnet dev-certs https --trust`.

## 6. Call it from Postman

1. Create a new request, choose type **gRPC**, and enter the server URL `localhost:49711` with TLS enabled (`grpcs://localhost:49711`).
2. Import the service definition: in the method selector choose "Import a .proto file" and select `file-manager-service/Protos/fileManager.proto` (server reflection is not enabled, so this step is required). The `FileManager` methods then appear in the method dropdown.
3. Call `GetToken` with the body `{ "secret": "<JWT_TOKEN_KEY from your secrets>" }` and copy the `token` from the response. `GetToken` is the only method that does not need a token.
4. For every other method, add the token on the **Authorization** tab: Bearer Token, or a message metadata entry `authorization: Bearer <token>`.
5. Try `CreateFolder` with e.g. `{ "entityName": "account", "folderName": "test-folder" }`, then check Storage Explorer: the folder should appear under the `documents` container. Then try `FolderFiles`, `DownloadFile` and `DeleteFile`.

The HTTP wrapper (`Controllers/FileManagerController.cs`) exposes the same operations as `POST /api/<method>` (for example `POST /api/token`, `POST /api/create-folder`) if you prefer a regular REST request. These require the same Bearer token, except `/api/token`.

A ready-made Postman collection for the HTTP wrapper is in `postman/FileManager.postman_collection.json` (currently `Get Token` and `File Exists`). Import it, set the `jwtSecret` collection variable to your `JWT_TOKEN_KEY`, run `Get Token` (it stores the token in the `token` variable), set `serverRelativeUrl` to the blob path you want to check (copy it from a `FolderFiles` response or Storage Explorer), then run `File Exists`. The collection uses `http://localhost:49712`, so it does not need the dev certificate.

## Troubleshooting

- `AzureBlobStorage requires a ConnectionString...` / `ContainerName must be a valid Azure container name`: check the `AzureBlobStorage` section; container names must be 3-63 lowercase letters, digits or hyphens.
- `ContainerNotFound`: the `documents` container has not been created (step 4).
- Connection refused on port 10000: Azurite is not running (`docker ps`, then `docker start Azurite`).
- Unauthenticated / `GetToken` fails: `JWT_TOKEN_KEY` is missing from user secrets, or the secret in the request does not match it.
