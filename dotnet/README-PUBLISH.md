# Mehnat Se Academy API — .NET 10 / SQL Server

This branch contains the .NET 10 API replacement. Existing /api/...php route names are retained so Flutter callers can keep their current paths. PHP files remain as migration reference; deploy the .NET application.

## Database

1. Import the converted MehnatSe_SQLServer.sql schema.
2. Run dotnet/sqlserver/002_bulk_orders.sql once for bulk cart checkout.
3. Run dotnet/sqlserver/003_admin_password_hash.sql once if the legacy admin login endpoint is used.
4. Set the SQL Server connection string privately on the host.

appsettings.json contains the server/database/user template but no working password. Replace SET_NEW_PASSWORD_IN_HOSTING_PANEL in private server configuration or set ConnectionStrings__MehnatSe. Never commit passwords.

Connection string format:

Server=db91395.databaseasp.net;Database=db91395;User Id=db91395;Password=YOUR_ROTATED_PASSWORD;Encrypt=False;MultipleActiveResultSets=True;TrustServerCertificate=True;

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

The publish project copies the existing PHP uploads into wwwroot/uploads and serves them at /api/uploads for the Flutter client. The deployed application must have write permission to wwwroot/uploads/ for new course, service, blog and lecture images.\n\nTarget host must support ASP.NET Core 10. IIS requires the .NET 10 Hosting Bundle. Linux requires a reverse proxy to Kestrel and a service definition.

PowerShell:

dotnet publish dotnet/MehnatSe.Api/MehnatSe.Api.csproj -c Release -r win-x64 --self-contained true -o published/win-x64

Linux:

dotnet publish dotnet/MehnatSe.Api/MehnatSe.Api.csproj -c Release -r linux-x64 --self-contained true -o published/linux-x64

PHP source is retained for reference. Do not switch production Flutter traffic until the workflow build passes and staging tests validate schema, payment, uploads and LiveKit egress.
