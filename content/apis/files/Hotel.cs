using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

// The hotel's database for the GraphQL lessons: rooms and their bookings,
// in a SQLite file, hotel.db, made fresh with the same rows at every run.

public class Room
{
    public int Number { get; set; }               // the key: 101, 102...
    public string Type { get; set; } = "";
    public int Capacity { get; set; }             // how many guests
    public decimal PricePerNight { get; set; }    // in rupees
    public List<Booking> Bookings { get; set; } = [];
}

public class Booking
{
    public int Id { get; set; }
    public string Guest { get; set; } = "";
    public int RoomNumber { get; set; }           // which room
    public int Nights { get; set; }
}

public class HotelDb(DbContextOptions<HotelDb> options) : DbContext(options)
{
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Booking> Bookings => Set<Booking>();

    // true: print each SQL command that EF Core sends to the database
    public static bool ShowSql { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder options) =>
        options.LogTo(PrintSql, [RelationalEventId.CommandExecuting],
            LogLevel.Debug, DbContextLoggerOptions.None);

    // EF Core's message is "Executing DbCommand [...]" and then the SQL
    private static void PrintSql(string message)
    {
        if (!ShowSql) return;
        Console.WriteLine(message[(message.IndexOf('\n') + 1)..].TrimEnd());
        Console.WriteLine();
    }

    // SQLite has no decimal type, so money is stored as a REAL number
    protected override void ConfigureConventions(
        ModelConfigurationBuilder conventions) =>
        conventions.Properties<decimal>().HaveConversion<double>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var room = model.Entity<Room>();
        room.HasKey(r => r.Number);                 // numbers are the keys
        room.Property(r => r.Number).ValueGeneratedNever();
        room.HasMany(r => r.Bookings).WithOne()
            .HasForeignKey(b => b.RoomNumber);

        room.HasData(
            Room(101, "Single", 1, 1800),
            Room(102, "Double", 2, 2600),
            Room(201, "Family", 4, 4200),
            Room(202, "Double, sea view", 2, 3100));

        model.Entity<Booking>().HasData(
            Booking(1, "asha", 102, 3),
            Booking(2, "ravi", 201, 2),
            Booking(3, "asha", 201, 1),
            Booking(4, "meera", 101, 4),
            Booking(5, "ravi", 202, 5));
    }

    private static Room Room(int number, string type, int capacity,
                             decimal price) =>
        new() { Number = number, Type = type, Capacity = capacity,
                PricePerNight = price };

    private static Booking Booking(int id, string guest, int room,
                                   int nights) =>
        new() { Id = id, Guest = guest, RoomNumber = room, Nights = nights };
}

public static class HotelSetup
{
    // Registers HotelDb (and a factory for it), using the file hotel.db.
    // EF Core's own log lines are hidden: ShowSql prints the SQL instead.
    public static void AddHotelDb(this WebApplicationBuilder builder)
    {
        builder.Services.AddDbContextFactory<HotelDb>(options =>
            options.UseSqlite("Data Source=hotel.db"));
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore",
                                  LogLevel.Warning);
    }

    // Deletes hotel.db and makes it again with the sample rows
    public static void ResetHotelDb(this WebApplication app,
                                    bool showSql = true)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HotelDb>();
        db.Database.EnsureDeleted();
        db.Database.EnsureCreated();
        HotelDb.ShowSql = showSql;
    }
}
