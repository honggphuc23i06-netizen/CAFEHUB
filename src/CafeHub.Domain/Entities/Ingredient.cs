using CafeHub.Domain.Common;
using CafeHub.Domain.Enums;

namespace CafeHub.Domain.Entities;

/// <summary>
/// Nguyên liệu pha chế / topping (tính riêng theo đơn vị: lít, ml, g, phần, gói...).
/// Thực đơn (Product) tính theo món; nguyên liệu quản lý tồn riêng và liên kết với món / topping.
/// </summary>
public class Ingredient : Entity
{
    public string Name { get; private set; } = string.Empty;

    /// <summary>Đơn vị tính: lít, ml, g, phần, gói...</summary>
    public string Unit { get; private set; } = string.Empty;

    /// <summary>Số lượng tồn kho hiện tại (≥ 0, hỗ trợ số thập phân như 1.5 lít).</summary>
    public decimal StockQuantity { get; private set; }

    /// <summary>Ngưỡng cảnh báo sắp hết (≥ 0).</summary>
    public decimal LowStockThreshold { get; private set; }

    /// <summary>Gợi ý nguyên liệu thay thế khi hết (vd: "Thạch cà phê, Kem phô mai").</summary>
    public string? SuggestedAlternative { get; private set; }

    /// <summary>Cờ nhân viên báo sắp hết thủ công (kể cả khi chưa xuống dưới ngưỡng).</summary>
    public bool IsLowStockReported { get; private set; }

    /// <summary>Ghi chú báo hết / sắp hết gần nhất của nhân viên.</summary>
    public string? ReportNote { get; private set; }

    private Ingredient() { }

    public Ingredient(string name, string unit, decimal initialStock, decimal lowStockThreshold, string? suggestedAlternative = null)
    {
        Update(name, unit, lowStockThreshold, suggestedAlternative);
        if (initialStock < 0) throw new ValidationException("Tồn kho ban đầu của nguyên liệu không được âm.");
        StockQuantity = initialStock;
    }

    public IngredientStockStatus Status
    {
        get
        {
            if (StockQuantity <= 0) return IngredientStockStatus.OutOfStock;
            if (StockQuantity <= LowStockThreshold || IsLowStockReported) return IngredientStockStatus.LowStock;
            return IngredientStockStatus.Available;
        }
    }

    public void Update(string name, string unit, decimal lowStockThreshold, string? suggestedAlternative)
    {
        Name = Guard.Required(name, "Tên nguyên liệu", 100);
        Unit = Guard.Required(unit, "Đơn vị tính", 30);
        if (lowStockThreshold < 0) throw new ValidationException("Ngưỡng sắp hết không được âm.");
        LowStockThreshold = lowStockThreshold;
        var alt = string.IsNullOrWhiteSpace(suggestedAlternative) ? null : suggestedAlternative.Trim();
        if (alt?.Length > 200) throw new ValidationException("Gợi ý thay thế tối đa 200 ký tự.");
        SuggestedAlternative = alt;
    }

    /// <summary>Chỉ Quản trị: nhập / điều chỉnh kho nguyên liệu.</summary>
    public void AdjustStock(decimal delta)
    {
        if (delta == 0) throw new ValidationException("Số lượng điều chỉnh phải khác 0.");
        var next = StockQuantity + delta;
        if (next < 0)
            throw new BusinessRuleException(ErrorCodes.InsufficientStock,
                $"Nguyên liệu '{Name}' không đủ để trừ (hiện còn {StockQuantity:0.##} {Unit}).");
        StockQuantity = next;
        if (StockQuantity > LowStockThreshold)
        {
            IsLowStockReported = false;
            ReportNote = null;
        }
    }

    /// <summary>Trừ nguyên liệu khi tạo đơn. Hết hoặc không đủ → chặn và gợi ý nguyên liệu thay thế.</summary>
    public void Deduct(decimal amount)
    {
        if (amount <= 0) return;
        if (StockQuantity < amount)
        {
            var hint = string.IsNullOrWhiteSpace(SuggestedAlternative)
                ? string.Empty
                : $" Gợi ý thay thế: {SuggestedAlternative}.";
            var msg = StockQuantity <= 0
                ? $"Nguyên liệu '{Name}' đã hết (0 {Unit}).{hint}"
                : $"Nguyên liệu '{Name}' chỉ còn {StockQuantity:0.##} {Unit}, không đủ {amount:0.##} {Unit}.{hint}";
            throw new BusinessRuleException(ErrorCodes.InsufficientStock, msg);
        }
        StockQuantity -= amount;
    }

    /// <summary>Hoàn lại nguyên liệu khi hủy đơn.</summary>
    public void Restore(decimal amount)
    {
        if (amount <= 0) return;
        StockQuantity += amount;
        if (StockQuantity > LowStockThreshold)
            IsLowStockReported = false;
    }

    /// <summary>Nhân viên báo hết nguyên liệu → đưa tồn về 0 để chặn bán và hiện gợi ý thay thế.</summary>
    public void ReportOutOfStock(string? reason)
    {
        ReportNote = Guard.Reason(reason);
        StockQuantity = 0;
        IsLowStockReported = false;
    }

    /// <summary>Nhân viên báo sắp hết nguyên liệu → bật cảnh báo cho Quản trị nhập thêm.</summary>
    public void ReportLowStock(string? reason)
    {
        ReportNote = Guard.Reason(reason);
        IsLowStockReported = true;
    }
}

/// <summary>Định mức nguyên liệu cho mỗi món trong thực đơn (vd: 1 ly Trà sữa tốn 15g Hồng trà + 0.15 lít Sữa tươi).</summary>
public class ProductIngredient
{
    public Guid ProductId { get; private set; }
    public Guid IngredientId { get; private set; }
    public Ingredient? Ingredient { get; private set; }

    /// <summary>Lượng nguyên liệu tiêu hao cho 1 đơn vị món.</summary>
    public decimal QuantityPerUnit { get; private set; }

    private ProductIngredient() { }

    public ProductIngredient(Guid productId, Guid ingredientId, decimal quantityPerUnit)
    {
        if (quantityPerUnit <= 0) throw new ValidationException("Định mức nguyên liệu phải > 0.");
        ProductId = productId;
        IngredientId = ingredientId;
        QuantityPerUnit = quantityPerUnit;
    }
}
