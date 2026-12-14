-- ShopDB: the practice database for the SQL course.
-- A small online shop: categories, products, customers, their orders,
-- the items in each order, and the people who work at the shop.
-- Every example in the course starts from exactly these tables and rows.

CREATE TABLE dbo.Categories (
    CategoryId  INT           NOT NULL IDENTITY(1, 1),
    Name        NVARCHAR(50)  NOT NULL,
    CONSTRAINT PK_Categories PRIMARY KEY (CategoryId),
    CONSTRAINT UQ_Categories_Name UNIQUE (Name)
);

CREATE TABLE dbo.Products (
    ProductId   INT            NOT NULL IDENTITY(1, 1),
    Name        NVARCHAR(100)  NOT NULL,
    CategoryId  INT            NULL,
    Price       DECIMAL(10, 2) NOT NULL,
    Stock       INT            NOT NULL CONSTRAINT DF_Products_Stock DEFAULT (0),
    CONSTRAINT PK_Products PRIMARY KEY (ProductId),
    CONSTRAINT FK_Products_Categories FOREIGN KEY (CategoryId)
        REFERENCES dbo.Categories (CategoryId),
    CONSTRAINT CK_Products_Price CHECK (Price >= 0),
    CONSTRAINT CK_Products_Stock CHECK (Stock >= 0)
);

CREATE TABLE dbo.Customers (
    CustomerId  INT            NOT NULL IDENTITY(1, 1),
    Name        NVARCHAR(100)  NOT NULL,
    Email       NVARCHAR(100)  NULL,
    City        NVARCHAR(50)   NULL,
    JoinedOn    DATE           NOT NULL,
    CONSTRAINT PK_Customers PRIMARY KEY (CustomerId),
    CONSTRAINT UQ_Customers_Email UNIQUE (Email)
);

CREATE TABLE dbo.Orders (
    OrderId     INT            NOT NULL IDENTITY(1, 1),
    CustomerId  INT            NOT NULL,
    OrderDate   DATE           NOT NULL,
    Status      NVARCHAR(20)   NOT NULL CONSTRAINT DF_Orders_Status DEFAULT ('Pending'),
    CONSTRAINT PK_Orders PRIMARY KEY (OrderId),
    CONSTRAINT FK_Orders_Customers FOREIGN KEY (CustomerId)
        REFERENCES dbo.Customers (CustomerId),
    CONSTRAINT CK_Orders_Status
        CHECK (Status IN ('Pending', 'Shipped', 'Delivered', 'Cancelled'))
);

CREATE TABLE dbo.OrderItems (
    OrderId     INT            NOT NULL,
    ProductId   INT            NOT NULL,
    Quantity    INT            NOT NULL,
    UnitPrice   DECIMAL(10, 2) NOT NULL,
    CONSTRAINT PK_OrderItems PRIMARY KEY (OrderId, ProductId),
    CONSTRAINT FK_OrderItems_Orders FOREIGN KEY (OrderId)
        REFERENCES dbo.Orders (OrderId),
    CONSTRAINT FK_OrderItems_Products FOREIGN KEY (ProductId)
        REFERENCES dbo.Products (ProductId),
    CONSTRAINT CK_OrderItems_Quantity CHECK (Quantity > 0)
);

CREATE TABLE dbo.Employees (
    EmployeeId  INT            NOT NULL IDENTITY(1, 1),
    Name        NVARCHAR(100)  NOT NULL,
    JobTitle    NVARCHAR(50)   NOT NULL,
    Department  NVARCHAR(30)   NOT NULL,
    ManagerId   INT            NULL,
    Salary      DECIMAL(10, 2) NOT NULL,
    HireDate    DATE           NOT NULL,
    CONSTRAINT PK_Employees PRIMARY KEY (EmployeeId),
    CONSTRAINT FK_Employees_Manager FOREIGN KEY (ManagerId)
        REFERENCES dbo.Employees (EmployeeId)
);
GO

INSERT INTO dbo.Categories (Name) VALUES
    ('Stationery'), ('Electronics'), ('Books'), ('Kitchen'), ('Toys');

INSERT INTO dbo.Products (Name, CategoryId, Price, Stock) VALUES
    ('Notebook',          1,    60.00, 120),
    ('Gel Pen',           1,    25.00, 300),
    ('Pencil Box',        1,    90.00,  45),
    ('Wireless Mouse',    2,   650.00,  30),
    ('USB Cable',         2,   199.00,  80),
    ('Headphones',        2,  1499.00,  12),
    ('C# for Beginners',  3,   450.00,  20),
    ('SQL Made Simple',   3,   399.00,  25),
    ('Water Bottle',      4,   299.00,   0),
    ('Gift Card',         NULL, 500.00, 100);

INSERT INTO dbo.Customers (Name, Email, City, JoinedOn) VALUES
    ('Asha Rao',    'asha@example.com',   'Mumbai',  '2025-01-10'),
    ('Ravi Kumar',  'ravi@example.com',   'Delhi',   '2025-02-14'),
    ('Meera Shah',  NULL,                 'Pune',    '2025-03-01'),
    ('Arjun Singh', 'arjun@example.com',  'Mumbai',  '2025-04-22'),
    ('Priya Nair',  'priya@example.com',  'Chennai', '2025-06-05'),
    ('Kabir Das',   'kabir@example.com',  NULL,      '2025-07-19'),
    ('Neha Gupta',  'neha@example.com',   'Delhi',   '2025-09-30'),
    ('Sameer Khan', 'sameer@example.com', 'Jaipur',  '2025-11-11');

INSERT INTO dbo.Orders (CustomerId, OrderDate, Status) VALUES
    (1, '2026-01-05', 'Delivered'),
    (2, '2026-01-12', 'Delivered'),
    (1, '2026-01-20', 'Delivered'),
    (3, '2026-02-02', 'Delivered'),
    (4, '2026-02-14', 'Delivered'),
    (5, '2026-02-20', 'Cancelled'),
    (2, '2026-03-03', 'Shipped'),
    (7, '2026-03-08', 'Shipped'),
    (1, '2026-03-15', 'Pending'),
    (4, '2026-03-21', 'Pending');

INSERT INTO dbo.OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES
    (1, 1, 3, 60.00),    (1, 2, 5, 25.00),
    (2, 4, 1, 650.00),
    (3, 7, 1, 450.00),   (3, 8, 1, 399.00),
    (4, 6, 1, 1499.00),
    (5, 2, 10, 25.00),   (5, 5, 1, 199.00),
    (6, 9, 2, 299.00),
    (7, 5, 2, 199.00),   (7, 1, 4, 60.00),
    (8, 10, 1, 500.00),
    (9, 6, 1, 1499.00),  (9, 4, 1, 650.00),
    (10, 7, 2, 450.00);

INSERT INTO dbo.Employees (Name, JobTitle, Department, ManagerId, Salary, HireDate) VALUES
    ('Vikram Mehta', 'Store Manager',     'Management', NULL, 90000.00, '2019-04-01'),
    ('Sunita Iyer',  'Sales Lead',        'Sales',      1,    60000.00, '2020-06-15'),
    ('Rahul Verma',  'IT Lead',           'IT',         1,    65000.00, '2020-09-01'),
    ('Anita Desai',  'Sales Associate',   'Sales',      2,    35000.00, '2022-01-10'),
    ('Farhan Ali',   'Sales Associate',   'Sales',      2,    35000.00, '2022-08-22'),
    ('Divya Pillai', 'Developer',         'IT',         3,    50000.00, '2023-03-13'),
    ('Karan Joshi',  'Developer',         'IT',         3,    48000.00, '2024-07-01'),
    ('Pooja Reddy',  'Support Executive', 'Support',    1,    30000.00, '2025-02-03');

-- Visits: a big table (20,000 rows) for the lessons on indexes and performance.
-- Each row is one visit to a page of the shop's website. The rows are made up by
-- the query below, the same way every time, so every example gives the same result.
CREATE TABLE dbo.Visits (
    VisitId     INT            NOT NULL IDENTITY(1, 1),
    SessionId   INT            NOT NULL,   -- a different number for every visit
    CustomerId  INT            NULL,       -- NULL: a visitor who wasn't signed in
    Page        NVARCHAR(30)   NOT NULL,
    VisitedAt   DATETIME2(0)   NOT NULL,
    Seconds     INT            NOT NULL,   -- how long the visitor stayed on the page
    CONSTRAINT PK_Visits PRIMARY KEY (VisitId)
);

WITH Digits AS (
    SELECT d FROM (VALUES (0), (1), (2), (3), (4), (5), (6), (7), (8), (9)) AS t (d)
),
Numbers AS (               -- the numbers 1 to 20,000
    SELECT a.d + b.d * 10 + c.d * 100 + e.d * 1000 + f.d * 10000 + 1 AS n
    FROM Digits AS a CROSS JOIN Digits AS b CROSS JOIN Digits AS c
    CROSS JOIN Digits AS e CROSS JOIN Digits AS f
    WHERE f.d < 2
)
INSERT INTO dbo.Visits (SessionId, CustomerId, Page, VisitedAt, Seconds)
SELECT (n * 7919) % 100003,
       NULLIF(n % 9, 0),
       CHOOSE(n % 6 + 1, 'Home', 'Products', 'Product details', 'Cart', 'Checkout', 'Help'),
       DATEADD(MINUTE, n * 26, '2025-04-01'),
       (n * 37) % 600 + 5
FROM Numbers
ORDER BY n;
GO
