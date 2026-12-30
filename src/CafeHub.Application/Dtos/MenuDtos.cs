using CafeHub.Domain.Entities;
using CafeHub.Domain.Enums;

namespace CafeHub.Application.Dtos;

public record CategoryDto(Guid Id, string Name, int SortOrder, bool IsActive, int ProductCount);

public record CategoryRequest(string Name, int SortOrder, bool IsActive = true);

public record ToppingDto(
    Guid Id,
    string Name,
    long Price,
    bool IsActive,
    Guid? IngredientId = null,
    IngredientStockStatus? IngredientStatus = null,
    decimal? IngredientStock = null,
    string? IngredientUnit = null,
    string? SuggestedAlternative = null)
{
    public static ToppingDto From(Topping t) => new(
        t.Id,
        t.Name,
        t.Price,
        t.IsActive,
        t.IngredientId,
        t.Ingredient?.Status,
        t.Ingredient?.StockQuantity,
        t.Ingredient?.Unit,
        t.Ingredient?.SuggestedAlternative);
}

public record ToppingRequest(string Name, long Price, bool IsActive = true, Guid? IngredientId = null, decimal IngredientQuantity = 1);

public record IngredientDto(
    Guid Id,
    string Name,
    string Unit,
    decimal StockQuantity,
    decimal LowStockThreshold,
    IngredientStockStatus Status,
    string? SuggestedAlternative,
    bool IsLowStockReported,
    string? ReportNote,
    Guid Version)
{
    public static IngredientDto From(Ingredient i) => new(
        i.Id, i.Name, i.Unit, i.StockQuantity, i.LowStockThreshold,
        i.Status, i.SuggestedAlternative, i.IsLowStockReported, i.ReportNote, i.Version);
}

public record CreateIngredientRequest(
    string Name,
    string Unit,
    decimal InitialStock,
    decimal LowStockThreshold,
    string? SuggestedAlternative);

public record UpdateIngredientRequest(
    string Name,
    string Unit,
    decimal LowStockThreshold,
    string? SuggestedAlternative);

public record AdjustIngredientStockRequest(decimal Delta, string Reason);

public record ReportIngredientRequest(string Reason);

public record ProductIngredientDto(
    Guid IngredientId,
    string IngredientName,
    string Unit,
    decimal QuantityPerUnit,
    decimal CurrentStock,
    IngredientStockStatus Status,
    string? SuggestedAlternative);

public record ProductSizeDto(Guid Id, string Name, long Price, bool IsActive);

public record ProductDto(
    Guid Id,
    Guid CategoryId,
    string CategoryName,
    string Name,
    string? Description,
    ProductStatus Status,
    bool TrackStock,
    int? StockQuantity,
    IReadOnlyList<ProductSizeDto> Sizes,
    IReadOnlyList<ToppingDto> Toppings,
    Guid Version,
    IReadOnlyList<ProductIngredientDto>? Ingredients = null)
{
    public static ProductDto From(Product p) => new(
        p.Id,
        p.CategoryId,
        p.Category?.Name ?? string.Empty,
        p.Name,
        p.Description,
        p.Status,
        p.TrackStock,
        p.StockQuantity,
        p.Sizes.OrderBy(s => s.Price).Select(s => new ProductSizeDto(s.Id, s.Name, s.Price, s.IsActive)).ToList(),
        p.AvailableToppings.OrderBy(t => t.Name).Select(ToppingDto.From).ToList(),
        p.Version,
        p.RecipeItems
            .Where(r => r.Ingredient != null)
            .OrderBy(r => r.Ingredient!.Name)
            .Select(r => new ProductIngredientDto(
                r.IngredientId,
                r.Ingredient!.Name,
                r.Ingredient.Unit,
                r.QuantityPerUnit,
                r.Ingredient.StockQuantity,
                r.Ingredient.Status,
                r.Ingredient.SuggestedAlternative))
            .ToList());
}

/// <summary>Id = null → thêm kích cỡ mới. Kích cỡ cũ không có trong danh sách sẽ bị ẩn (không xóa cứng).</summary>
public record ProductSizeRequest(Guid? Id, string Name, long Price, bool IsActive = true);

/// <summary>TrackStock và InitialStock chỉ dùng khi tạo mới.</summary>
public record ProductRequest(
    Guid CategoryId,
    string Name,
    string? Description,
    bool TrackStock,
    int? InitialStock,
    IReadOnlyList<ProductSizeRequest> Sizes,
    IReadOnlyList<Guid>? ToppingIds);

public record ChangeProductStatusRequest(ProductStatus Status);

public record StockAdjustmentRequest(int Delta, string Reason);

/// <summary>Thực đơn cho màn hình quầy: danh mục kèm món (trừ món Ngừng bán).</summary>
public record MenuCategoryDto(Guid Id, string Name, IReadOnlyList<ProductDto> Products);
