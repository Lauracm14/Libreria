using DigitalLibrary.Infrastructure.Data;           // AppDbContext
using DigitalLibrary.Infrastructure.Identity;     // AppUser (ajusta el namespace si lo tienes en otro lado)
using DigitalLibrary.Domain.Entities;             // Book, UserBook
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ================== DB ==================
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ================== Identity ==================
builder.Services.AddIdentityCore<AppUser>(opt =>
{
    opt.User.RequireUniqueEmail = true;
    opt.Password.RequiredLength = 6;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddSignInManager<SignInManager<AppUser>>();

// Servicios requeridos por IdentityCore
builder.Services.AddAuthentication();                 // registra IAuthenticationSchemeProvider
builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();            // usado por SignInManager
builder.Services.AddSingleton(TimeProvider.System);   // requerido por SecurityStampValidator

// ================== Swagger / CORS ==================
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddCors(opt =>
{
    opt.AddPolicy("dev", p => p
        .AllowAnyOrigin()
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();

app.UseCors("dev");

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHttpsRedirection();
}

// ==== AuthZ pipeline ====
app.UseAuthentication();
app.UseAuthorization();

// ================== Ping ==================
app.MapGet("/", () => Results.Ok(new { ok = true, service = "Digital Library API" }));

// ============================================================================
// ======================  USUARIOS (REGISTRO + CRUD)  ========================
// ============================================================================
app.MapPost("/api/users", async (UserManager<AppUser> um, CreateUserDto dto) =>
{
    var user = new AppUser
    {
        UserName  = dto.Email,
        Email     = dto.Email,
        FirstName = dto.FirstName,
        LastName  = dto.LastName
    };
    var result = await um.CreateAsync(user, dto.Password);
    return result.Succeeded
        ? Results.Created($"/api/users/{user.Id}", new UserReadDto(user.Id, user.FirstName, user.LastName, user.Email!))
        : Results.BadRequest(result.Errors);
});

app.MapGet("/api/users", (UserManager<AppUser> um) =>
    Results.Ok(um.Users.Select(u => new UserReadDto(u.Id, u.FirstName, u.LastName, u.Email!)))
);

app.MapGet("/api/users/{id}", async (UserManager<AppUser> um, string id) =>
{
    var u = await um.FindByIdAsync(id);
    return u is null
        ? Results.NotFound()
        : Results.Ok(new UserReadDto(u.Id, u.FirstName, u.LastName, u.Email!));
});

app.MapPut("/api/users/{id}", async (UserManager<AppUser> um, string id, UpdateUserDto dto) =>
{
    var u = await um.FindByIdAsync(id);
    if (u is null) return Results.NotFound();

    if (!string.IsNullOrWhiteSpace(dto.Email) && dto.Email != u.Email)
    {
        u.Email = dto.Email;
        u.UserName = dto.Email;
    }
    if (!string.IsNullOrWhiteSpace(dto.FirstName)) u.FirstName = dto.FirstName;
    if (!string.IsNullOrWhiteSpace(dto.LastName))  u.LastName  = dto.LastName;

    var result = await um.UpdateAsync(u);
    return result.Succeeded ? Results.NoContent() : Results.BadRequest(result.Errors);
});

app.MapPost("/api/users/{id}/password", async (UserManager<AppUser> um, string id, ChangePasswordDto dto) =>
{
    var u = await um.FindByIdAsync(id);
    if (u is null) return Results.NotFound();

    var result = await um.ChangePasswordAsync(u, dto.CurrentPassword, dto.NewPassword);
    return result.Succeeded ? Results.NoContent() : Results.BadRequest(result.Errors);
});

app.MapDelete("/api/users/{id}", async (UserManager<AppUser> um, string id) =>
{
    var u = await um.FindByIdAsync(id);
    if (u is null) return Results.NotFound();

    var result = await um.DeleteAsync(u);
    return result.Succeeded ? Results.NoContent() : Results.BadRequest(result.Errors);
});

// ============================================================================
// ==========================   LIBROS (CRUD)   ===============================
// ============================================================================
app.MapGet("/api/books", async (AppDbContext db) =>
    Results.Ok(await db.Books.AsNoTracking().ToListAsync()));

app.MapGet("/api/books/{id:guid}", async (AppDbContext db, Guid id) =>
    await db.Books.FindAsync(id) is { } b ? Results.Ok(b) : Results.NotFound());

app.MapPost("/api/books", async (AppDbContext db, BookCreateDto dto) =>
{
    var book = new Book { Title = dto.Title, Author = dto.Author, Year = dto.Year, CoverImageUrl = dto.CoverImageUrl };
    db.Books.Add(book);
    await db.SaveChangesAsync();
    return Results.Created($"/api/books/{book.Id}", book);
});

app.MapPut("/api/books/{id:guid}", async (AppDbContext db, Guid id, BookUpdateDto dto) =>
{
    var b = await db.Books.FindAsync(id);
    if (b is null) return Results.NotFound();
    b.Title = dto.Title; b.Author = dto.Author; b.Year = dto.Year; b.CoverImageUrl = dto.CoverImageUrl;
    await db.SaveChangesAsync();
    return Results.NoContent();
});

app.MapDelete("/api/books/{id:guid}", async (AppDbContext db, Guid id) =>
{
    var b = await db.Books.FindAsync(id);
    if (b is null) return Results.NotFound();
    db.Remove(b);
    await db.SaveChangesAsync();
    return Results.NoContent();
});

// ============================================================================
// ===============  COLECCIÓN DEL USUARIO: rating + review  ===================
// ============================================================================

// Añadir un libro a la colección del usuario (con rating/review opcional)
app.MapPost("/api/users/{userId}/collection/{bookId:guid}", async (
    AppDbContext db, string userId, Guid bookId, UpsertUserBookDto? dto) =>
{
    var bookExists = await db.Books.AnyAsync(b => b.Id == bookId);
    var userExists = await db.Users.AnyAsync(u => u.Id == userId);
    if (!userExists || !bookExists) return Results.NotFound(new { message = "Usuario o libro no existe." });

    var exists = await db.UserBooks.FindAsync(userId, bookId);
    if (exists is not null) return Results.Conflict(new { message = "El libro ya está en la colección." });

    var rating = dto?.Rating;
    if (rating is not null && (rating < 1 || rating > 5))
        return Results.BadRequest(new { message = "Rating debe estar entre 1 y 5." });

    var ub = new UserBook
    {
        UserId = userId,
        BookId = bookId,
        Rating = rating,
        Review = dto?.Review
    };

    db.UserBooks.Add(ub);
    await db.SaveChangesAsync();
    return Results.Created($"/api/users/{userId}/collection/{bookId}", new
    {
        ub.UserId, ub.BookId, ub.Rating, ub.Review
    });
});

// Listar la colección del usuario (incluye datos del libro + rating/review)
app.MapGet("/api/users/{userId}/collection", async (AppDbContext db, string userId) =>
{
    var userExists = await db.Users.AnyAsync(u => u.Id == userId);
    if (!userExists) return Results.NotFound(new { message = "Usuario no existe." });

    var items = await db.UserBooks
        .Where(ub => ub.UserId == userId)
        .Join(db.Books, ub => ub.BookId, b => b.Id, (ub, b) => new UserBookReadDto(
            b.Id, b.Title, b.Author, b.Year, b.CoverImageUrl, ub.Rating, ub.Review))
        .AsNoTracking()
        .ToListAsync();

    return Results.Ok(items);
});

// Calificar y/o escribir/editar reseña (PATCH)
app.MapPatch("/api/users/{userId}/collection/{bookId:guid}", async (
    AppDbContext db, string userId, Guid bookId, UpsertUserBookDto dto) =>
{
    var ub = await db.UserBooks.FindAsync(userId, bookId);
    if (ub is null) return Results.NotFound(new { message = "El libro no está en la colección del usuario." });

    if (dto.Rating is not null && (dto.Rating < 1 || dto.Rating > 5))
        return Results.BadRequest(new { message = "Rating debe estar entre 1 y 5." });

    if (dto.Rating is not null) ub.Rating = dto.Rating;
    if (dto.Review is not null) ub.Review = dto.Review;

    await db.SaveChangesAsync();
    return Results.NoContent();
});

// Eliminar un libro de la colección
app.MapDelete("/api/users/{userId}/collection/{bookId:guid}", async (AppDbContext db, string userId, Guid bookId) =>
{
    var ub = await db.UserBooks.FindAsync(userId, bookId);
    if (ub is null) return Results.NotFound();

    db.UserBooks.Remove(ub);
    await db.SaveChangesAsync();
    return Results.NoContent();
});

app.Run();

// ========================== DTOs ==========================
public record CreateUserDto(string FirstName, string LastName, string Email, string Password);
public record UpdateUserDto(string? FirstName, string? LastName, string? Email);
public record ChangePasswordDto(string CurrentPassword, string NewPassword);
public record UserReadDto(string Id, string? FirstName, string? LastName, string Email);

public record BookCreateDto(string Title, string Author, int Year, string? CoverImageUrl);
public record BookUpdateDto(string Title, string Author, int Year, string? CoverImageUrl);

public record UpsertUserBookDto(int? Rating, string? Review);

public record UserBookReadDto(
    Guid BookId,
    string Title,
    string Author,
    int Year,
    string? CoverImageUrl,
    int? Rating,
    string? Review
);
