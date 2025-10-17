# DigitalLibrary

API mínima para una biblioteca digital con:

Gestión de usuarios (Identity Core).

CRUD de libros.

Colección del usuario con calificaciones (1–5) y reseñas.

Tech stack: .NET 8 (Web API minimal), EF Core 8 (SqlServer), ASP.NET Core Identity.

## Requisitos

.NET SDK 8.x

Docker Desktop (con WSL2 en Windows)

PowerShell o Bash

(Opcional) Azure Data Studio / SSMS

(Opcional) VS Code + C# Dev Kit

Estructura del proyecto
DigitalLibrary.sln
├─ DigitalLibrary.Api/                # API (Minimal APIs, Swagger)
│  ├─ Program.cs
│  └─ Properties/launchSettings.json
├─ DigitalLibrary.Infrastructure/     # EF Core, DbContext, Identity (AppUser)
│  ├─ Data/AppDbContext.cs
│  ├─ Identity/AppUser.cs
│  └─ Migrations/                     # Se genera al crear migraciones
└─ DigitalLibrary.Domain/             # Entidades de dominio (Book, UserBook, etc.)

Base de datos (SQL Server en Docker)

## Crear volumen y contenedor

PowerShell

docker volume create mssql_data
docker run `
-e "ACCEPT_EULA=Y" `
  -e "MSSQL_SA_PASSWORD=YourStrong!Passw0rd" `
-p 1433:1433 `
  --name mssql `
--restart=unless-stopped `
  -v mssql_data:/var/opt/mssql `
  -d mcr.microsoft.com/mssql/server:2022-latest

Bash

docker volume create mssql_data
docker run -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=YourStrong!Passw0rd" \
  -p 1433:1433 --name mssql --restart=unless-stopped \
  -v mssql_data:/var/opt/mssql -d mcr.microsoft.com/mssql/server:2022-latest

Crear base, usuario y permisos:

docker exec -i mssql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "YourStrong!Passw0rd" -C -Q "IF DB_ID('DigitalLibraryDb') IS NULL CREATE DATABASE [DigitalLibraryDb];"
docker exec -i mssql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "YourStrong!Passw0rd" -C -Q "IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name='appuser') CREATE LOGIN appuser WITH PASSWORD='StrongP@ssw0rd';"
docker exec -i mssql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "YourStrong!Passw0rd" -C -d DigitalLibraryDb -Q "IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name='appuser') CREATE USER appuser FOR LOGIN appuser; EXEC sp_addrolemember N'db_owner', N'appuser';"

Configuración (appsettings / secretos)

DigitalLibrary.Api/appsettings.Development.json

{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost,1433;Database=DigitalLibraryDb;User Id=appuser;Password=StrongP@ssw0rd;Encrypt=False;TrustServerCertificate=True;"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Information"
    }
  },
  "AllowedHosts": "*"
}

Recomendado en dev: User Secrets

cd DigitalLibrary.Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=DigitalLibraryDb;User Id=appuser;Password=StrongP@ssw0rd;Encrypt=False;TrustServerCertificate=True;"

Migraciones de EF Core

Instalar herramienta (una vez):

dotnet tool install --global dotnet-ef

Crear/aplicar migraciones:

## desde la raíz de la solución

dotnet ef migrations add InitialCreate -s DigitalLibrary.Api -p DigitalLibrary.Infrastructure
dotnet ef database update -s DigitalLibrary.Api -p DigitalLibrary.Infrastructure

Si agregas campos como Review o Rating:

dotnet ef migrations add AddReviewAndRatingToUserBook -s DigitalLibrary.Api -p DigitalLibrary.Infrastructure
dotnet ef database update -s DigitalLibrary.Api -p DigitalLibrary.Infrastructure

Ejecutar la API

## asegurarse de que Docker y el contenedor estén arriba

docker start mssql

## correr la API (Development)

dotnet run --project DigitalLibrary.Api

La consola mostrará algo como:

Now listening on: <http://localhost:5243>

Swagger: <http://localhost:5243/swagger>

Si quieres HTTPS en local:

dotnet dev-certs https --trust
$env:ASPNETCORE_URLS = "<https://localhost:7243;http://localhost:5243>"
dotnet run --project DigitalLibrary.Api

Endpoints principales
Usuarios

POST /api/users → registrar usuario
Body:

{ "firstName":"Ada", "lastName":"Lovelace", "email":"<ada@demo.com>", "password":"Passw0rd!" }

GET /api/users → listar usuarios

GET /api/users/{id} → detalle usuario

PUT /api/users/{id} → actualizar datos (first/last/email)

{ "firstName":"Ada", "lastName":"L.", "email":"<ada@demo.com>" }

POST /api/users/{id}/password → cambiar contraseña

{ "currentPassword":"Passw0rd!", "newPassword":"Nuev0Pass!" }

DELETE /api/users/{id} → eliminar

Libros

GET /api/books → listar

GET /api/books/{id} → detalle

POST /api/books → crear

{ "title":"Clean Code", "author":"Robert C. Martin", "year":2008, "coverImageUrl": null }

PUT /api/books/{id} → actualizar

DELETE /api/books/{id} → eliminar

Colección del usuario (rating + reseña)

POST /api/users/{userId}/collection/{bookId}
Body (opcional):

{ "rating": 5, "review": "Excelente lectura." }

GET /api/users/{userId}/collection → listar libros del usuario (con rating/review)

PATCH /api/users/{userId}/collection/{bookId} → editar rating/reseña

{ "rating": 4, "review": "Muy bueno." }

DELETE /api/users/{userId}/collection/{bookId} → quitar de la colección

Ejemplos rápidos (curl)

## Crear usuario

curl -X POST <http://localhost:5243/api/users> \
 -H "Content-Type: application/json" \
 -d '{"firstName":"Ada","lastName":"Lovelace","email":"<ada@demo.com>","password":"Passw0rd!"}'

## Crear libro

curl -X POST <http://localhost:5243/api/books> \
 -H "Content-Type: application/json" \
 -d '{"title":"Clean Code","author":"Robert C. Martin","year":2008}'

## Añadir a colección con review

curl -X POST <http://localhost:5243/api/users/{userId}/collection/{bookId}> \
 -H "Content-Type: application/json" \
 -d '{"rating":5,"review":"Excelente"}'

Desarrollo
CORS

En Program.cs existe una política abierta para dev:

builder.Services.AddCors(opt =>
{
    opt.AddPolicy("dev", p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});
app.UseCors("dev");

En producción, restringe con .WithOrigins("<https://tu-frontend.com>").

Semilla de datos (opcional)

Antes de app.Run():

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<`AppDbContext`>();
    await db.Database.MigrateAsync();
    if (!await db.Books.AnyAsync())
    {
        db.Books.AddRange(
            new Book { Title = "Clean Code", Author = "Robert C. Martin", Year = 2008 },
            new Book { Title = "The Pragmatic Programmer", Author = "Hunt/Thomas", Year = 1999 }
        );
        await db.SaveChangesAsync();
    }
}

Solución de problemas

ERR_SSL_PROTOCOL_ERROR en Swagger:
Ejecuta dotnet dev-certs https --trust o usa solo HTTP ($env:ASPNETCORE_URLS="<http://localhost:5243>").

Error 10061 (conexión rechazada) a SQL:

docker ps debe mostrar 0.0.0.0:1433->1433/tcp.

Test-NetConnection localhost -Port 1433 (Windows) debe dar True.

Verifica la cadena en appsettings.Development.json.

dotnet-ef no encontrado:
dotnet tool install --global dotnet-ef y agrega ~/.dotnet/tools al PATH si hace falta.

Incompatibilidad de frameworks (NU1201):
Alinea todos los proyectos a net8.0. Evita paquetes 9.x si estás en net8.

Roadmap (opcionales)

Autenticación con JWT (proteger endpoints).

Paginación para /api/books y /api/users.

Búsqueda por título/autor.

Docker Compose para api + db.

Tests (xUnit + Moq).
