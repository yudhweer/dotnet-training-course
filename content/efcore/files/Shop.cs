// Shop.cs: the practice shop that the examples in this course share.
// It is the same little shop as in the SQL course: categories, products,
// customers, orders (with the items in each order) and employees.
// You will learn every part of this file during the course. For now,
// all you need is ShopContext.Fresh() at the bottom of the context.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

public class Category
{
    public int CategoryId { get; set; }
    public string Name { get; set; } = "";
    public List<Product> Products { get; set; } = []; // its products
}

public class Product
{
    public int ProductId { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public int? CategoryId { get; set; }  // null: no category (Gift Card)
    public Category? Category { get; set; }
}

public class Customer
{
    public int CustomerId { get; set; }
    public string Name { get; set; } = "";
    public string? Email { get; set; }
    public string? City { get; set; }
    public DateOnly JoinedOn { get; set; }
    public List<Order> Orders { get; set; } = [];     // their orders
}

public class Order
{
    public int OrderId { get; set; }
    public DateOnly OrderDate { get; set; }
    public string Status { get; set; } = "Pending"; // or Shipped,
    public int CustomerId { get; set; }              // Delivered, Cancelled
    public Customer Customer { get; set; } = null!;
    public List<OrderItem> Items { get; set; } = []; // what was bought
}

public class OrderItem
{
    public int OrderItemId { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }  // the price when it was bought
}

public class Employee
{
    public int EmployeeId { get; set; }
    public string Name { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public string Department { get; set; } = "";
    public decimal Salary { get; set; }
    public DateOnly HireDate { get; set; }
    public int? ManagerId { get; set; }       // null: the top boss
    public Employee? Manager { get; set; }
    public List<Employee> Team { get; set; } = []; // who they manage
}

public class ShopContext : DbContext
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Employee> Employees => Set<Employee>();

    // true: print each SQL command that EF Core sends to the database.
    public bool ShowSql { get; set; }

    // How many SQL commands this context has sent (for the speed lessons).
    public int CommandCount { get; private set; }

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        options.UseSqlite("Data Source=shop.db"); // the file shop.db
        options.LogTo(PrintSql, [RelationalEventId.CommandExecuting],
            LogLevel.Debug, DbContextLoggerOptions.None);
    }

    // EF Core's message is "Executing DbCommand [...]" and then the SQL.
    private void PrintSql(string message)
    {
        CommandCount++;
        if (!ShowSql) return;
        Console.WriteLine(message[(message.IndexOf('\n') + 1)..].TrimEnd());
        Console.WriteLine();
    }

    // SQLite has no decimal type, so money is stored as a REAL number.
    // That lets the database sort and compare prices.
    protected override void ConfigureConventions(
        ModelConfigurationBuilder conventions)
    {
        conventions.Properties<decimal>().HaveConversion<double>();
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Employee>()                 // an employee's manager
            .HasOne(e => e.Manager)              // is also an employee
            .WithMany(e => e.Team);

        // Keep the order history: a product that was sold, or a customer
        // who has orders, can't be deleted (just like ShopDB in SQL).
        model.Entity<OrderItem>()
            .HasOne(i => i.Product).WithMany()
            .OnDelete(DeleteBehavior.Restrict);
        model.Entity<Order>()
            .HasOne(o => o.Customer).WithMany(c => c.Orders)
            .OnDelete(DeleteBehavior.Restrict);

        ShopData.Seed(model);                    // the sample rows
    }

    // A brand-new shop with the sample rows, so every run starts the same.
    public static ShopContext Fresh(bool showSql = false)
    {
        var db = new ShopContext();
        db.Database.EnsureDeleted();  // throw away the old shop.db
        db.Database.EnsureCreated();  // make the tables and sample rows
        db.ShowSql = showSql;
        db.CommandCount = 0;          // count only the example's commands
        return db;
    }
}

// The sample rows: the same ones as in the SQL course's ShopDB.
public static class ShopData
{
    public static void Seed(ModelBuilder model)
    {
        model.Entity<Category>().HasData(
            new Category { CategoryId = 1, Name = "Stationery" },
            new Category { CategoryId = 2, Name = "Electronics" },
            new Category { CategoryId = 3, Name = "Books" },
            new Category { CategoryId = 4, Name = "Kitchen" },
            new Category { CategoryId = 5, Name = "Toys" });

        model.Entity<Product>().HasData(
            P(1, "Notebook", 1, 60m, 120),
            P(2, "Gel Pen", 1, 25m, 300),
            P(3, "Pencil Box", 1, 90m, 45),
            P(4, "Wireless Mouse", 2, 650m, 30),
            P(5, "USB Cable", 2, 199m, 80),
            P(6, "Headphones", 2, 1499m, 12),
            P(7, "C# for Beginners", 3, 450m, 20),
            P(8, "SQL Made Simple", 3, 399m, 25),
            P(9, "Water Bottle", 4, 299m, 0),
            P(10, "Gift Card", null, 500m, 100));

        model.Entity<Customer>().HasData(
            C(1, "Asha Rao", "asha@example.com", "Mumbai", "2025-01-10"),
            C(2, "Ravi Kumar", "ravi@example.com", "Delhi", "2025-02-14"),
            C(3, "Meera Shah", null, "Pune", "2025-03-01"),
            C(4, "Arjun Singh", "arjun@example.com", "Mumbai", "2025-04-22"),
            C(5, "Priya Nair", "priya@example.com", "Chennai", "2025-06-05"),
            C(6, "Kabir Das", "kabir@example.com", null, "2025-07-19"),
            C(7, "Neha Gupta", "neha@example.com", "Delhi", "2025-09-30"),
            C(8, "Sameer Khan", "sameer@example.com", "Jaipur", "2025-11-11"));

        model.Entity<Order>().HasData(
            O(1, 1, "2026-01-05", "Delivered"),     // id, customer, date, status
            O(2, 2, "2026-01-12", "Delivered"),
            O(3, 1, "2026-01-20", "Delivered"),
            O(4, 3, "2026-02-02", "Delivered"),
            O(5, 4, "2026-02-14", "Delivered"),
            O(6, 5, "2026-02-20", "Cancelled"),
            O(7, 2, "2026-03-03", "Shipped"),
            O(8, 7, "2026-03-08", "Shipped"),
            O(9, 1, "2026-03-15", "Pending"),
            O(10, 4, "2026-03-21", "Pending"));

        model.Entity<OrderItem>().HasData(   // id, order, product, qty, price
            I(1, 1, 1, 3, 60m), I(2, 1, 2, 5, 25m), I(3, 2, 4, 1, 650m),
            I(4, 3, 7, 1, 450m), I(5, 3, 8, 1, 399m), I(6, 4, 6, 1, 1499m),
            I(7, 5, 2, 10, 25m), I(8, 5, 5, 1, 199m), I(9, 6, 9, 2, 299m),
            I(10, 7, 5, 2, 199m), I(11, 7, 1, 4, 60m), I(12, 8, 10, 1, 500m),
            I(13, 9, 6, 1, 1499m), I(14, 9, 4, 1, 650m), I(15, 10, 7, 2, 450m));

        model.Entity<Employee>().HasData(
            E(1, "Vikram Mehta", "Store Manager", "Management", null, 90000m,
                "2019-04-01"),
            E(2, "Sunita Iyer", "Sales Lead", "Sales", 1, 60000m, "2020-06-15"),
            E(3, "Rahul Verma", "IT Lead", "IT", 1, 65000m, "2020-09-01"),
            E(4, "Anita Desai", "Sales Associate", "Sales", 2, 35000m,
                "2022-01-10"),
            E(5, "Farhan Ali", "Sales Associate", "Sales", 2, 35000m,
                "2022-08-22"),
            E(6, "Divya Pillai", "Developer", "IT", 3, 50000m, "2023-03-13"),
            E(7, "Karan Joshi", "Developer", "IT", 3, 48000m, "2024-07-01"),
            E(8, "Pooja Reddy", "Support Executive", "Support", 1, 30000m,
                "2025-02-03"));
    }

    static Product P(int id, string name, int? category, decimal price,
        int stock) => new()
        {
            ProductId = id, Name = name, CategoryId = category,
            Price = price, Stock = stock,
        };

    static Customer C(int id, string name, string? email, string? city,
        string joined) => new()
        {
            CustomerId = id, Name = name, Email = email, City = city,
            JoinedOn = DateOnly.Parse(joined),
        };

    static Order O(int id, int customer, string date, string status) => new()
    {
        OrderId = id, CustomerId = customer,
        OrderDate = DateOnly.Parse(date), Status = status,
    };

    static OrderItem I(int id, int order, int product, int quantity,
        decimal price) => new()
        {
            OrderItemId = id, OrderId = order, ProductId = product,
            Quantity = quantity, UnitPrice = price,
        };

    static Employee E(int id, string name, string title, string department,
        int? manager, decimal salary, string hired) => new()
        {
            EmployeeId = id, Name = name, JobTitle = title,
            Department = department, ManagerId = manager, Salary = salary,
            HireDate = DateOnly.Parse(hired),
        };
}
