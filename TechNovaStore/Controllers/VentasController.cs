using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechNovaStore.Data;
using TechNovaStore.Models;

namespace TechNovaStore.Controllers
{
    [Authorize(Roles = "Admin")]

    public class VentasController : Controller
    {
        private readonly ApplicationDbContext _context;

        public VentasController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string searchCliente, DateTime? fecha)
        {
            var ventas = _context.Ventas
                .Include(v => v.Cliente)
                .ToList();

            // Filtro por nombre del cliente
            if (!string.IsNullOrEmpty(searchCliente))
            {
                ventas = ventas
                    .Where(v => v.Cliente.Nombre.Contains(searchCliente))
                    .ToList();
            }

            // Filtro por fecha
            if (fecha.HasValue)
            {
                ventas = ventas
                    .Where(v => v.Fecha.Date == fecha.Value.Date)
                    .ToList();
            }

            return View(ventas);
        }

        public async Task<IActionResult> Details(int id)
        {
            var venta = await _context.Ventas
                .Include(v => v.Cliente)
                .Include(v => v.Detalles)
                    .ThenInclude(d => d.Producto)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (venta == null)
            {
                return NotFound();
            }

            return View(venta);
        }


        // GET: Ventas/Create
        public IActionResult Create()
        {
            ViewBag.Clientes = _context.Clientes.ToList();
            ViewBag.Productos = _context.Productos.ToList();
            return View();
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int ClienteId, int[] ProductoId, int[] Cantidad)
        {
            if (ProductoId == null || Cantidad == null || ProductoId.Length == 0)
            {
                ModelState.AddModelError("", "Debe seleccionar al menos un producto.");
                ViewBag.Clientes = _context.Clientes.ToList();
                ViewBag.Productos = _context.Productos.ToList();
                return View();
            }

            decimal totalVenta = 0;

            // 🔥 Validar stock acumulando errores
            bool hayErrores = false;

            for (int i = 0; i < ProductoId.Length; i++)
            {
                var producto = await _context.Productos.FindAsync(ProductoId[i]);

                if (producto == null)
                {
                    ModelState.AddModelError("", $"Producto con ID {ProductoId[i]} no encontrado.");
                    hayErrores = true;
                    continue;
                }

                if (producto.Stock < Cantidad[i])
                {
                    ModelState.AddModelError("",
                        $"Stock insuficiente para {producto.Nombre}. Disponible: {producto.Stock}, solicitado: {Cantidad[i]}.");

                    hayErrores = true;
                }
            }

            // Si hubo errores, recargar combos y regresar a la vista
            if (hayErrores)
            {
                ViewBag.Clientes = _context.Clientes.ToList();
                ViewBag.Productos = _context.Productos.ToList();
                return View();
            }

            // Crear venta
            var venta = new Venta
            {
                ClienteId = ClienteId,
                Fecha = DateTime.Now,
                Total = 0
            };

            _context.Ventas.Add(venta);
            await _context.SaveChangesAsync();

            // Crear detalles
            for (int i = 0; i < ProductoId.Length; i++)
            {
                var producto = await _context.Productos.FindAsync(ProductoId[i]);

                decimal subtotal = producto.PrecioUnitario * Cantidad[i];
                totalVenta += subtotal;

                var detalle = new DetalleVenta
                {
                    VentaId = venta.Id,
                    ProductoId = ProductoId[i],
                    Cantidad = Cantidad[i],
                    PrecioUnitario = producto.PrecioUnitario,
                    Subtotal = subtotal
                };

                _context.DetalleVentas.Add(detalle);

                // Descontar stock
                producto.Stock -= Cantidad[i];
                _context.Productos.Update(producto);
            }

            // Actualizar total
            venta.Total = totalVenta;
            _context.Ventas.Update(venta);

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }
    }
}