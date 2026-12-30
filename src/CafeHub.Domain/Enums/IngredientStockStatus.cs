namespace CafeHub.Domain.Enums;

/// <summary>Trạng thái tồn kho của nguyên liệu (tính riêng theo đơn vị g, ml, lít, phần...).</summary>
public enum IngredientStockStatus
{
    Available = 0,
    LowStock = 1,
    OutOfStock = 2
}
