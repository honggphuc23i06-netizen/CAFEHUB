using CafeHub.Application.Abstractions;
using CafeHub.Application.Services;
using CafeHub.Domain.Entities;
using CafeHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CafeHub.Infrastructure.Persistence;

/// <summary>Khởi tạo CSDL và dữ liệu mẫu khi chạy lần đầu (FR-AUTH-05).</summary>
public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db, IPasswordHasher hasher, IClock clock,
        string adminPassword, string staffPassword)
    {
        var isPostgres = db.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true;
        if (isPostgres && db.Database.GetMigrations().Any())
            await db.Database.MigrateAsync();
        else
            await db.Database.EnsureCreatedAsync();

        var now = clock.UtcNow;

        // Cấu hình mặc định
        foreach (var (key, meta) in SettingsAndAuditService.Defaults)
        {
            if (!await db.SystemSettings.AnyAsync(s => s.Key == key))
                db.SystemSettings.Add(new SystemSetting(key, meta.Default, now));
        }

        // Tài khoản mặc định
        if (!await db.Users.AnyAsync())
        {
            db.Users.AddRange(
                new User("admin", "Quản trị viên", hasher.Hash(adminPassword), UserRole.Admin, now),
                new User("nv01", "Nguyễn Văn An", hasher.Hash(staffPassword), UserRole.Staff, now)
            );
        }

        // Bàn mẫu
        if (!await db.CafeTables.AnyAsync())
        {
            db.CafeTables.AddRange(
                new CafeTable("B01", "Tầng 1"),
                new CafeTable("B02", "Tầng 1"),
                new CafeTable("B03", "Tầng 1"),
                new CafeTable("B04", "Tầng 1"),
                new CafeTable("B05", "Sân vườn"),
                new CafeTable("B06", "Sân vườn"),
                new CafeTable("T2-01", "Tầng 2"),
                new CafeTable("T2-02", "Tầng 2")
            );
        }

        // Nguyên liệu mẫu (tính riêng theo đơn vị: lít, ml, g, phần...)
        Ingredient? ingMilk = null, ingCondensedMilk = null, ingBlackTea = null, ingCoffeePowder = null,
            ingPearl = null, ingCheese = null, ingJelly = null, ingPeach = null;

        if (!await db.Ingredients.AnyAsync())
        {
            ingMilk = new Ingredient("Sữa tươi", "lít", 5m, 1m, "Sữa đặc, Sữa yến mạch");
            ingCondensedMilk = new Ingredient("Sữa đặc", "ml", 2000m, 300m, "Sữa tươi");
            ingBlackTea = new Ingredient("Hồng trà", "g", 500m, 100m, "Trà ô long, Trà xanh");
            ingCoffeePowder = new Ingredient("Cà phê bột rang mộc", "g", 1000m, 200m, "Cà phê hạt Arabica");
            ingPearl = new Ingredient("Trân châu đen", "phần", 10m, 3m, "Thạch cà phê, Kem phô mai");
            ingCheese = new Ingredient("Kem phô mai", "phần", 15m, 4m, "Trân châu đen, Thạch cà phê");
            ingJelly = new Ingredient("Thạch cà phê", "phần", 20m, 5m, "Trân châu đen");
            ingPeach = new Ingredient("Đào ngâm", "phần", 12m, 3m, "Thạch cà phê, Trân châu đen");
            db.Ingredients.AddRange(ingMilk, ingCondensedMilk, ingBlackTea, ingCoffeePowder,
                ingPearl, ingCheese, ingJelly, ingPeach);
        }

        // Thực đơn mẫu (tính theo món)
        if (!await db.Categories.AnyAsync())
        {
            var catCoffee = new Category("Cà phê", 1);
            var catTea = new Category("Trà & Trà sữa", 2);
            var catPackaged = new Category("Cà phê đóng gói", 3);
            db.Categories.AddRange(catCoffee, catTea, catPackaged);

            var tPearl = new Topping("Trân châu đen", 5000, ingPearl?.Id, 1m);
            var tCheese = new Topping("Kem phô mai", 10000, ingCheese?.Id, 1m);
            var tJelly = new Topping("Thạch cà phê", 7000, ingJelly?.Id, 1m);
            db.Toppings.AddRange(tPearl, tCheese, tJelly);

            var cfSua = new Product(catCoffee.Id, "Cà phê sữa đá", "Pha phin đậm vị, sữa đặc", false, null);
            cfSua.AddSize("M", 29000);
            cfSua.AddSize("L", 35000);
            cfSua.SetToppings([tJelly, tCheese]);
            if (ingCoffeePowder != null) cfSua.AddIngredient(ingCoffeePowder.Id, 25m);
            if (ingCondensedMilk != null) cfSua.AddIngredient(ingCondensedMilk.Id, 30m);

            var cfDen = new Product(catCoffee.Id, "Cà phê đen đá", "Cà phê rang mộc nguyên chất", false, null);
            cfDen.AddSize("M", 25000);
            cfDen.AddSize("L", 30000);
            cfDen.SetToppings([tJelly]);
            if (ingCoffeePowder != null) cfDen.AddIngredient(ingCoffeePowder.Id, 25m);

            var bacXiu = new Product(catCoffee.Id, "Bạc xỉu", "Nhiều sữa, thơm nhẹ vị cà phê", false, null);
            bacXiu.AddSize("M", 32000);
            bacXiu.AddSize("L", 38000);
            bacXiu.SetToppings([tJelly, tCheese]);
            if (ingCoffeePowder != null) bacXiu.AddIngredient(ingCoffeePowder.Id, 15m);
            if (ingMilk != null) bacXiu.AddIngredient(ingMilk.Id, 0.12m);
            if (ingCondensedMilk != null) bacXiu.AddIngredient(ingCondensedMilk.Id, 20m);

            var traSua = new Product(catTea.Id, "Trà sữa truyền thống", "Hồng trà ủ đậm kết hợp sữa béo", false, null);
            traSua.AddSize("M", 35000);
            traSua.AddSize("L", 42000);
            traSua.SetToppings([tPearl, tCheese, tJelly]);
            if (ingBlackTea != null) traSua.AddIngredient(ingBlackTea.Id, 15m);
            if (ingMilk != null) traSua.AddIngredient(ingMilk.Id, 0.15m);

            var traDao = new Product(catTea.Id, "Trà đào cam sả", "Thanh mát, có lát đào giòn", false, null);
            traDao.AddSize("M", 39000);
            traDao.AddSize("L", 45000);
            traDao.SetToppings([tPearl]);
            if (ingBlackTea != null) traDao.AddIngredient(ingBlackTea.Id, 10m);
            if (ingPeach != null) traDao.AddIngredient(ingPeach.Id, 1m);

            var hatCf = new Product(catPackaged.Id, "Cà phê hạt Arabica 250g", "Rang vừa, đóng túi van 1 chiều", true, 15);
            hatCf.AddSize("250g", 120000);

            db.Products.AddRange(cfSua, cfDen, bacXiu, traSua, traDao, hatCf);
        }
        else if (ingPearl != null && !await db.ProductIngredients.AnyAsync())
        {
            // Trường hợp DB đã có thực đơn từ trước, tự liên kết Topping & Công thức với nguyên liệu vừa seed
            var toppings = await db.Toppings.ToListAsync();
            foreach (var t in toppings)
            {
                if (t.Name.Contains("Trân châu", StringComparison.OrdinalIgnoreCase)) t.LinkIngredient(ingPearl.Id, 1m);
                else if (t.Name.Contains("Kem phô mai", StringComparison.OrdinalIgnoreCase) && ingCheese != null) t.LinkIngredient(ingCheese.Id, 1m);
                else if (t.Name.Contains("Thạch", StringComparison.OrdinalIgnoreCase) && ingJelly != null) t.LinkIngredient(ingJelly.Id, 1m);
            }

            var existingProducts = await db.Products.ToListAsync();
            foreach (var p in existingProducts)
            {
                if (p.Name.Contains("Trà sữa", StringComparison.OrdinalIgnoreCase))
                {
                    if (ingBlackTea != null) db.ProductIngredients.Add(new ProductIngredient(p.Id, ingBlackTea.Id, 15m));
                    if (ingMilk != null) db.ProductIngredients.Add(new ProductIngredient(p.Id, ingMilk.Id, 0.15m));
                }
                else if (p.Name.Contains("Trà đào", StringComparison.OrdinalIgnoreCase))
                {
                    if (ingBlackTea != null) db.ProductIngredients.Add(new ProductIngredient(p.Id, ingBlackTea.Id, 10m));
                    if (ingPeach != null) db.ProductIngredients.Add(new ProductIngredient(p.Id, ingPeach.Id, 1m));
                }
                else if (p.Name.Contains("Cà phê sữa", StringComparison.OrdinalIgnoreCase))
                {
                    if (ingCoffeePowder != null) db.ProductIngredients.Add(new ProductIngredient(p.Id, ingCoffeePowder.Id, 25m));
                    if (ingCondensedMilk != null) db.ProductIngredients.Add(new ProductIngredient(p.Id, ingCondensedMilk.Id, 30m));
                }
                else if (p.Name.Contains("Cà phê đen", StringComparison.OrdinalIgnoreCase))
                {
                    if (ingCoffeePowder != null) db.ProductIngredients.Add(new ProductIngredient(p.Id, ingCoffeePowder.Id, 25m));
                }
                else if (p.Name.Contains("Bạc xỉu", StringComparison.OrdinalIgnoreCase))
                {
                    if (ingCoffeePowder != null) db.ProductIngredients.Add(new ProductIngredient(p.Id, ingCoffeePowder.Id, 15m));
                    if (ingMilk != null) db.ProductIngredients.Add(new ProductIngredient(p.Id, ingMilk.Id, 0.12m));
                    if (ingCondensedMilk != null) db.ProductIngredients.Add(new ProductIngredient(p.Id, ingCondensedMilk.Id, 20m));
                }
            }
        }

        // Mã giảm giá mẫu
        if (!await db.Coupons.AnyAsync())
        {
            db.Coupons.AddRange(
                new Coupon("GIAM10", DiscountType.Percentage, 10, 20000, 50000, now.AddDays(-1), now.AddMonths(3), 100),
                new Coupon("GIAM15K", DiscountType.FixedAmount, 15000, null, 80000, now.AddDays(-1), now.AddMonths(3), 50)
            );
        }

        await db.SaveChangesAsync();
    }
}
