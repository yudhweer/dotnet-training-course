// Products.cs: the practice shop that the Web API course's examples share.
// A Product model and a ProductStore service that keeps the products in a
// list in memory, so the examples need no database (Module 13 adds one).

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public int Stock { get; set; }
}

public class ProductStore
{
    private readonly List<Product> _products =
    [
        new() { Id = 1, Name = "Notebook", Price = 60, Stock = 120 },
        new() { Id = 2, Name = "Gel Pen", Price = 25, Stock = 300 },
        new() { Id = 3, Name = "Pencil Box", Price = 90, Stock = 45 },
        new() { Id = 4, Name = "Wireless Mouse", Price = 650, Stock = 18 },
        new() { Id = 5, Name = "Headphones", Price = 1499, Stock = 7 },
    ];

    // Many requests can arrive at the same moment, so only one at a time
    // may read or change the list (Module 15 of the C# course: lock).
    private readonly object _lock = new();

    public List<Product> All()
    {
        lock (_lock) return [.. _products];
    }

    public Product? Find(int id)
    {
        lock (_lock) return _products.FirstOrDefault(p => p.Id == id);
    }

    public Product Add(Product product)
    {
        lock (_lock)
        {
            product.Id = _products.Count == 0 ? 1 : _products.Max(p => p.Id) + 1;
            _products.Add(product);
            return product;
        }
    }

    public bool Update(Product product)
    {
        lock (_lock)
        {
            var index = _products.FindIndex(p => p.Id == product.Id);
            if (index < 0) return false;
            _products[index] = product;
            return true;
        }
    }

    public bool Remove(int id)
    {
        lock (_lock) return _products.RemoveAll(p => p.Id == id) > 0;
    }
}
