using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Runtime.Caching;
using AdoNetCachedWebApi.Models;

namespace AdoNetCachedWebApi.Data
{
    public class ProductRepository
    {
        private readonly string _connectionString;
        private readonly MemoryCache _cache = MemoryCache.Default;
        private readonly int _cacheMinutes;

        public ProductRepository()
        {
            _connectionString = ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
            int minutes;
            _cacheMinutes = int.TryParse(ConfigurationManager.AppSettings["ProductCacheMinutes"], out minutes)
                ? Math.Max(1, minutes) : 5;
        }

        // Disconnected model: DataAdapter fills an in-memory DataSet.
        public DataSet GetProductsDataSet()
        {
            const string cacheKey = "products_dataset";
            var cached = _cache.Get(cacheKey) as DataSet;
            if (cached != null) return cached;

            var dataSet = new DataSet();
            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(
                "SELECT ProductId, Name, Description, Price, Stock, CreatedAt FROM dbo.Products ORDER BY ProductId;", connection))
            using (var adapter = new SqlDataAdapter(command))
            {
                adapter.Fill(dataSet, "Products");
            }

            _cache.Set(cacheKey, dataSet.Copy(),
                DateTimeOffset.UtcNow.AddMinutes(_cacheMinutes));
            return dataSet;
        }

        public Product GetById(int id)
        {
            const string sql = @"SELECT ProductId, Name, Description, Price, Stock, CreatedAt
                                 FROM dbo.Products WHERE ProductId = @ProductId;";
            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@ProductId", SqlDbType.Int).Value = id;
                connection.Open();
                using (var reader = command.ExecuteReader(CommandBehavior.SingleRow))
                {
                    if (!reader.Read()) return null;
                    return MapProduct(reader);
                }
            }
        }

        public int Create(Product product)
        {
            const string sql = @"INSERT INTO dbo.Products (Name, Description, Price, Stock)
                                 VALUES (@Name, @Description, @Price, @Stock);
                                 SELECT CAST(SCOPE_IDENTITY() AS INT);";
            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                AddProductParameters(command, product);
                connection.Open();
                int id = (int)command.ExecuteScalar();
                ClearProductCache();
                return id;
            }
        }

        public bool Update(int id, Product product)
        {
            const string sql = @"UPDATE dbo.Products
                                 SET Name=@Name, Description=@Description, Price=@Price, Stock=@Stock
                                 WHERE ProductId=@ProductId;";
            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                AddProductParameters(command, product);
                command.Parameters.Add("@ProductId", SqlDbType.Int).Value = id;
                connection.Open();
                bool updated = command.ExecuteNonQuery() > 0;
                if (updated) ClearProductCache();
                return updated;
            }
        }

        public bool Delete(int id)
        {
            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(
                "DELETE FROM dbo.Products WHERE ProductId=@ProductId;", connection))
            {
                command.Parameters.Add("@ProductId", SqlDbType.Int).Value = id;
                connection.Open();
                bool deleted = command.ExecuteNonQuery() > 0;
                if (deleted) ClearProductCache();
                return deleted;
            }
        }

        // Connected model + transaction: order and order items succeed or fail together.
        public int CreateOrder(OrderRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.CustomerName) ||
                request.Items == null || request.Items.Count == 0)
                throw new ArgumentException("Customer name and at least one order item are required.");

            using (var connection = new SqlConnection(_connectionString))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        decimal total = 0m;
                        var validatedItems = new List<Tuple<int, int, decimal>>();

                        foreach (var item in request.Items)
                        {
                            if (item.ProductId <= 0 || item.Quantity <= 0)
                                throw new ArgumentException("ProductId and quantity must be positive.");

                            using (var priceCommand = new SqlCommand(
                                "SELECT Price FROM dbo.Products WHERE ProductId=@ProductId;", connection, transaction))
                            {
                                priceCommand.Parameters.Add("@ProductId", SqlDbType.Int).Value = item.ProductId;
                                object result = priceCommand.ExecuteScalar();
                                if (result == null)
                                    throw new InvalidOperationException("Product not found: " + item.ProductId);

                                decimal price = Convert.ToDecimal(result);
                                total += price * item.Quantity;
                                validatedItems.Add(Tuple.Create(item.ProductId, item.Quantity, price));
                            }
                        }

                        int orderId;
                        using (var orderCommand = new SqlCommand(
                            @"INSERT INTO dbo.Orders (CustomerName, TotalAmount)
                              VALUES (@CustomerName, @TotalAmount);
                              SELECT CAST(SCOPE_IDENTITY() AS INT);", connection, transaction))
                        {
                            orderCommand.Parameters.Add("@CustomerName", SqlDbType.NVarChar, 120).Value = request.CustomerName.Trim();
                            var totalParameter = orderCommand.Parameters.Add("@TotalAmount", SqlDbType.Decimal);
                            totalParameter.Precision = 18;
                            totalParameter.Scale = 2;
                            totalParameter.Value = total;
                            orderId = (int)orderCommand.ExecuteScalar();
                        }

                        foreach (var item in validatedItems)
                        {
                            using (var itemCommand = new SqlCommand(
                                @"INSERT INTO dbo.OrderItems (OrderId, ProductId, Quantity, UnitPrice)
                                  VALUES (@OrderId, @ProductId, @Quantity, @UnitPrice);", connection, transaction))
                            {
                                itemCommand.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;
                                itemCommand.Parameters.Add("@ProductId", SqlDbType.Int).Value = item.Item1;
                                itemCommand.Parameters.Add("@Quantity", SqlDbType.Int).Value = item.Item2;
                                var priceParameter = itemCommand.Parameters.Add("@UnitPrice", SqlDbType.Decimal);
                                priceParameter.Precision = 18;
                                priceParameter.Scale = 2;
                                priceParameter.Value = item.Item3;
                                itemCommand.ExecuteNonQuery();
                            }
                        }

                        transaction.Commit();
                        return orderId;
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }
        }

        private static Product MapProduct(IDataRecord row)
        {
            return new Product
            {
                ProductId = Convert.ToInt32(row["ProductId"]),
                Name = Convert.ToString(row["Name"]),
                Description = row["Description"] == DBNull.Value ? null : Convert.ToString(row["Description"]),
                Price = Convert.ToDecimal(row["Price"]),
                Stock = Convert.ToInt32(row["Stock"]),
                CreatedAt = Convert.ToDateTime(row["CreatedAt"])
            };
        }

        private static void AddProductParameters(SqlCommand command, Product product)
        {
            command.Parameters.Add("@Name", SqlDbType.NVarChar, 120).Value = product.Name.Trim();
            command.Parameters.Add("@Description", SqlDbType.NVarChar, 500).Value =
                (object)product.Description ?? DBNull.Value;
            var price = command.Parameters.Add("@Price", SqlDbType.Decimal);
            price.Precision = 18; price.Scale = 2; price.Value = product.Price;
            command.Parameters.Add("@Stock", SqlDbType.Int).Value = product.Stock;
        }

        public void ClearProductCache()
        {
            _cache.Remove("products_dataset");
        }
    }
}
