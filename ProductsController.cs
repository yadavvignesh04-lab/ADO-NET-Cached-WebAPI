using System;
using System.Collections.Generic;
using System.Data;
using System.Net;
using System.Web.Http;
using AdoNetCachedWebApi.Data;
using AdoNetCachedWebApi.Models;

namespace AdoNetCachedWebApi.Controllers
{
    [RoutePrefix("api/products")]
    public class ProductsController : ApiController
    {
        private readonly ProductRepository _repository = new ProductRepository();

        [HttpGet, Route("")]
        public IHttpActionResult GetAll()
        {
            DataSet data = _repository.GetProductsDataSet();
            var products = new List<Product>();
            foreach (DataRow row in data.Tables["Products"].Rows)
            {
                products.Add(new Product
                {
                    ProductId = Convert.ToInt32(row["ProductId"]),
                    Name = Convert.ToString(row["Name"]),
                    Description = row["Description"] == DBNull.Value ? null : Convert.ToString(row["Description"]),
                    Price = Convert.ToDecimal(row["Price"]),
                    Stock = Convert.ToInt32(row["Stock"]),
                    CreatedAt = Convert.ToDateTime(row["CreatedAt"])
                });
            }
            return Ok(products);
        }

        [HttpGet, Route("{id:int}")]
        public IHttpActionResult GetById(int id)
        {
            var product = _repository.GetById(id);
            if (product == null) return NotFound();
            return Ok(product);
        }

        [HttpPost, Route("")]
        public IHttpActionResult Create(Product product)
        {
            if (product == null || string.IsNullOrWhiteSpace(product.Name) ||
                product.Name.Length > 120 || product.Price < 0 || product.Stock < 0)
                return BadRequest("Provide a valid name, non-negative price, and non-negative stock.");

            int id = _repository.Create(product);
            product.ProductId = id;
            return Content(HttpStatusCode.Created, product);
        }

        [HttpPut, Route("{id:int}")]
        public IHttpActionResult Update(int id, Product product)
        {
            if (product == null || string.IsNullOrWhiteSpace(product.Name) ||
                product.Name.Length > 120 || product.Price < 0 || product.Stock < 0)
                return BadRequest("Provide a valid name, non-negative price, and non-negative stock.");

            if (!_repository.Update(id, product)) return NotFound();
            return StatusCode(HttpStatusCode.NoContent);
        }

        [HttpDelete, Route("{id:int}")]
        public IHttpActionResult Delete(int id)
        {
            if (!_repository.Delete(id)) return NotFound();
            return Ok(new { message = "Product deleted successfully." });
        }
    }
}
