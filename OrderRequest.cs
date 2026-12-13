using System.Collections.Generic;

namespace AdoNetCachedWebApi.Models
{
    public class OrderRequest
    {
        public string CustomerName { get; set; }
        public List<OrderItemRequest> Items { get; set; }
    }

    public class OrderItemRequest
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
    }
}
