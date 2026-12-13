using System;
using System.Net;
using System.Web.Http;
using AdoNetCachedWebApi.Data;
using AdoNetCachedWebApi.Models;

namespace AdoNetCachedWebApi.Controllers
{
    [RoutePrefix("api/orders")]
    public class OrdersController : ApiController
    {
        private readonly ProductRepository _repository = new ProductRepository();

        [HttpPost, Route("")]
        public IHttpActionResult Create(OrderRequest request)
        {
            try
            {
                int orderId = _repository.CreateOrder(request);
                return Content(HttpStatusCode.Created, new
                {
                    orderId = orderId,
                    message = "Order and order items created successfully."
                });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return Content(HttpStatusCode.BadRequest, new { error = ex.Message });
            }
        }
    }
}
