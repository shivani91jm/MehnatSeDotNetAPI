# Mehnat Se Academy API — .NET 10 / SQL Server

This branch contains the .NET 10 API replacement. Existing /api/...php route names are retained so Flutter callers can keep their current paths. PHP files remain as migration reference; deploy the .NET application.

## Swagger / API testing

Swagger UI is enabled by default so the deployed API can be explored and tested in a browser.

- Swagger UI: `https://YOUR-API-HOST/swagger`
- OpenAPI JSON: `https://YOUR-API-HOST/swagger/v1/swagger.json`
- Health and database check: `https://YOUR-API-HOST/api/health`

Use the Swagger page's **Try it out** button to send requests and inspect status codes and response bodies. The existing API routes, including legacy `.php` suffixes, are documented from the mapped minimal API endpoints. Set the host configuration value `Swagger__Enabled=false` to disable Swagger when it is no longer needed.

## Database

1. Import your separately maintained SQL Server schema before running the API.
2. Ensure the target SQL Server database has the tables and columns required by the API.
3. Set the SQL Server connection string privately on the host.

appsettings.json contains the server/database/user template but no working password. Replace SET_NEW_PASSWORD_IN_HOSTING_PANEL in private server configuration or set ConnectionStrings__MehnatSe. Never commit passwords.

Connection string format:

`Server=db91395.databaseasp.net;Database=db91395;User Id=db91395;Password=YOUR_ROTATED_PASSWORD;Encrypt=False;MultipleActiveResultSets=True;TrustServerCertificate=True;`

## Required private server configuration

- ConnectionStrings__MehnatSe — SQL Server connection string.
- Jwt__Secret — at least 32 random bytes, stable across API instances.
- Razorpay__KeyId and Razorpay__KeySecret — matching Razorpay credentials.
- LiveKit__ApiKey, LiveKit__ApiSecret and LiveKit__Url.
- R2__AccessKey, R2__SecretKey, R2__Bucket, R2__Endpoint and R2__PublicBaseUrl.

Equivalent environment variables are supported: MEHNATSE_JWT_SECRET, RAZORPAY_KEY_ID, RAZORPAY_KEY_SECRET, LIVEKIT_API_KEY, LIVEKIT_API_SECRET, LIVEKIT_URL, R2_ACCESS_KEY, R2_SECRET_KEY, R2_BUCKET, R2_ENDPOINT and R2_PUBLIC_BASE_URL. Rotate credentials previously present in PHP source or pasted into chat.

## Migrated route groups

- Authentication: register, login, legacy login alias, profile and logout.
- Courses: list, single, create/update/delete, details, my courses, enrollment check, teacher sections and lecture creation.
- Content: blogs CRUD/list/single, services CRUD/list, contact submission and contact list.
- Checkout: single-course Razorpay order and verified payment; bulk order and bulk verification.
- Live classes: LiveKit token, egress token, start egress and stop egress.

Bulk checkout currently rejects non-empty coupon codes because the supplied schema has no coupon table or validation rules. Test all routes on staging before switching Flutter to this API.

## Publish

GitHub Actions creates self-contained published-linux-x64.zip and published-win-x64.zip artifacts. Download the required artifact from a successful workflow run and extract it to the application directory. Do not upload the source folder.

The publish project copies the existing PHP uploads into wwwroot/uploads and serves them at /api/uploads for the Flutter client. The deployed application must have write permission to wwwroot/uploads/ for new course, service, blog and lecture images.

Target host must support ASP.NET Core 10. IIS requires the .NET 10 Hosting Bundle. Linux requires a reverse proxy to Kestrel and a service definition.

PowerShell:

`dotnet publish dotnet/MehnatSe.Api/MehnatSe.Api.csproj -c Release -r win-x64 --self-contained true -o published/win-x64`

Linux:

`dotnet publish dotnet/MehnatSe.Api/MehnatSe.Api.csproj -c Release -r linux-x64 --self-contained true -o published/linux-x64`

PHP source is retained for reference. Do not switch production Flutter traffic until the workflow build passes and staging tests validate schema, payment, uploads and LiveKit egress.