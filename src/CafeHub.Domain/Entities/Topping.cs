using CafeHub.Domain.Common;

namespace CafeHub.Domain.Entities;

public class Topping : Entity
{
    public string Name { get; private set; } = string.Empty;

    /// <summary>Giá VND, ≥ 0 (BR-10).</summary>
    public long Price { get; private set; }

    public bool IsActive { get; private set; } = true;

    /// <summary>Liên kết nguyên liệu riêng của topping (vd: Trân châu đen → 1 phần).</summary>
    public Guid? IngredientId { get; private set; }
    public Ingredient? Ingredient { get; private set; }
    public decimal IngredientQuantity { get; private set; } = 1;

    public List<Product> Products { get; private set; } = new();

    private Topping() { }

    public Topping(string name, long price, Guid? ingredientId = null, decimal ingredientQuantity = 1)
    {
        Update(name, price, true);
        LinkIngredient(ingredientId, ingredientQuantity);
    }

    public void Update(string name, long price, bool isActive)
    {
        Name = Guard.Required(name, "Tên topping");
        if (price < 0) throw new ValidationException("Giá topping không được âm.");
        Price = price;
        IsActive = isActive;
    }

    public void LinkIngredient(Guid? ingredientId, decimal quantity = 1)
    {
        if (ingredientId.HasValue && quantity <= 0)
            throw new ValidationException("Định mức nguyên liệu của topping phải > 0.");
        IngredientId = ingredientId;
        IngredientQuantity = ingredientId.HasValue ? quantity : 1;
    }
}
