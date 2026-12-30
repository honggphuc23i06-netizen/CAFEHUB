using CafeHub.Application.Abstractions;
using CafeHub.Application.Dtos;
using CafeHub.Domain.Common;
using CafeHub.Domain.Entities;
using CafeHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CafeHub.Application.Services;

public class OrderService
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ICurrentUser _current;
    private readonly IOrderNotifier _notifier;
    private readonly SettingsAndAuditService _audit;

    public OrderService(IAppDbContext db, IClock clock, ICurrentUser current,
        IOrderNotifier notifier, SettingsAndAuditService audit)
    {
        _db = db;
        _clock = clock;
        _current = current;
        _notifier = notifier;
        _audit = audit;
    }

    /// <summary>
    /// Tạo đơn mới cho phiên bàn. Trả về (OrderDto, IsDuplicate): nếu cùng Idempotency-Key đã tồn tại
    /// thì trả đúng đơn cũ với IsDuplicate = true (HTTP 200) thay vì tạo trùng (BR-26).
    /// </summary>
    public async Task<(OrderDto Order, bool IsDuplicate)> CreateOrderAsync(
        Guid sessionId, string idempotencyKey, CreateOrderRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new ValidationException("Thiếu header Idempotency-Key.");

        var key = idempotencyKey.Trim();
        var existing = await FindByIdempotencyAsync(sessionId, key, ct);
        if (existing is not null)
            return (existing, true);

        if (!await _audit.GetBoolAsync("Order.AcceptingOrders", ct))
            throw new BusinessRuleException(ErrorCodes.NotAcceptingOrders, "Hệ thống đang tạm ngưng nhận đơn mới.");

        var session = await _db.TableSessions
                          .Include(s => s.Table)
                          .Include(s => s.Orders)
                          .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
                      ?? throw new NotFoundException("Phiên bàn", sessionId);

        session.EnsureOpen();

        if (req.Items is null || req.Items.Count == 0)
            throw new ValidationException("Đơn phải có ít nhất một món.");

        var productIds = req.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _db.Products
            .Include(p => p.Sizes)
            .Include(p => p.AvailableToppings).ThenInclude(t => t.Ingredient)
            .Include(p => p.RecipeItems).ThenInclude(r => r.Ingredient)
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        var orderItems = new List<OrderItem>();
        foreach (var line in req.Items)
        {
            if (!products.TryGetValue(line.ProductId, out var product))
                throw new NotFoundException("Sản phẩm", line.ProductId);

            var item = OrderItem.Create(product, line.ProductSizeId,
                line.ToppingIds ?? [], line.Quantity, line.SugarLevel, line.IceLevel);
            orderItems.Add(item);
        }

        // Trừ kho cho từng dòng: hàng đóng gói + nguyên liệu pha chế + nguyên liệu của topping.
        foreach (var item in orderItems)
        {
            var product = products[item.ProductId];
            product.DeductStock(item.Quantity);

            foreach (var recipe in product.RecipeItems)
                recipe.Ingredient?.Deduct(recipe.QuantityPerUnit * item.Quantity);

            foreach (var chosen in item.Toppings)
            {
                var topping = product.AvailableToppings.FirstOrDefault(t => t.Id == chosen.ToppingId);
                if (topping?.Ingredient is not null)
                    topping.Ingredient.Deduct(topping.IngredientQuantity * item.Quantity);
            }
        }

        var maxPreparing = await _audit.GetIntAsync("Order.MaxPreparingPerSession", ct);
        var order = Order.Create(session.Id, key, req.Note, _current.UserId, _clock.UtcNow, orderItems);
        session.AddOrder(order, maxPreparing);
        _db.Orders.Add(order);

        _audit.Log("CreateOrder", nameof(Order), order.Id, null,
            new { SessionId = session.Id, Table = session.Table?.Number, ItemCount = order.Items.Count, order.Total });

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Trường hợp 2 request gửi song song cùng Idempotency-Key: trả lại đơn người đầu tạo.
            _db.ClearTracking();
            var dup = await FindByIdempotencyAsync(sessionId, key, ct);
            if (dup is not null) return (dup, true);
            throw;
        }

        await _notifier.OrderChangedAsync(order.Id, session.Id, NotifierEvents.OrderCreated, ct);
        return (await GetOrderAsync(order.Id, ct), false);
    }

    public async Task<IReadOnlyList<OrderDto>> GetQueueAsync(IReadOnlyCollection<OrderState>? states, CancellationToken ct = default)
    {
        var filter = states is { Count: > 0 } ? states : [OrderState.Preparing, OrderState.Ready];
        var orders = await _db.Orders.AsNoTracking()
            .Include(o => o.Items).ThenInclude(i => i.Toppings)
            .Where(o => filter.Contains(o.State))
            .OrderBy(o => o.CreatedAt)
            .ToListAsync(ct);

        return await MapOrdersAsync(orders, ct);
    }

    public async Task<OrderDto> GetOrderAsync(Guid orderId, CancellationToken ct = default)
    {
        var order = await _db.Orders.AsNoTracking()
                        .Include(o => o.Items).ThenInclude(i => i.Toppings)
                        .FirstOrDefaultAsync(o => o.Id == orderId, ct)
                    ?? throw new NotFoundException("Đơn hàng", orderId);

        return (await MapOrdersAsync([order], ct))[0];
    }

    public async Task<OrderDto> MarkReadyAsync(Guid orderId, OrderActionRequest? req, CancellationToken ct = default)
    {
        var order = await LoadOrderForTransitionAsync(orderId, req?.Version, ct);
        var before = order.State;
        order.MarkReady(_current.UserId, _clock.UtcNow);
        _audit.Log("OrderReady", nameof(Order), order.Id, new { State = before }, new { order.State });
        await _db.SaveChangesAsync(ct);
        await _notifier.OrderChangedAsync(order.Id, order.TableSessionId, NotifierEvents.OrderStateChanged, ct);
        return await GetOrderAsync(order.Id, ct);
    }

    public async Task<OrderDto> CompleteAsync(Guid orderId, OrderActionRequest? req, CancellationToken ct = default)
    {
        var order = await LoadOrderForTransitionAsync(orderId, req?.Version, ct);
        var before = order.State;
        order.Complete(_current.UserId, _clock.UtcNow);
        _audit.Log("OrderComplete", nameof(Order), order.Id, new { State = before }, new { order.State });
        await _db.SaveChangesAsync(ct);
        await _notifier.OrderChangedAsync(order.Id, order.TableSessionId, NotifierEvents.OrderStateChanged, ct);
        return await GetOrderAsync(order.Id, ct);
    }

    public async Task<OrderDto> CancelAsync(Guid orderId, CancelOrderRequest req, CancellationToken ct = default)
    {
        var order = await LoadOrderForTransitionAsync(orderId, req.Version, ct, includeItems: true);
        var before = order.State;
        order.Cancel(req.Reason, _current.Role, _current.UserId, _clock.UtcNow);

        // Cộng lại tồn kho cho hàng đóng gói và nguyên liệu riêng (BR-18).
        var productIds = order.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _db.Products
            .Include(p => p.RecipeItems).ThenInclude(r => r.Ingredient)
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        var toppingIds = order.Items.SelectMany(i => i.Toppings).Select(t => t.ToppingId).Distinct().ToList();
        var toppings = toppingIds.Count > 0
            ? await _db.Toppings.Include(t => t.Ingredient)
                .Where(t => toppingIds.Contains(t.Id))
                .ToDictionaryAsync(t => t.Id, ct)
            : new Dictionary<Guid, Topping>();

        foreach (var item in order.Items)
        {
            if (products.TryGetValue(item.ProductId, out var p))
            {
                p.RestoreStock(item.Quantity);
                foreach (var recipe in p.RecipeItems)
                    recipe.Ingredient?.Restore(recipe.QuantityPerUnit * item.Quantity);
            }

            foreach (var chosen in item.Toppings)
            {
                if (toppings.TryGetValue(chosen.ToppingId, out var t) && t.Ingredient is not null)
                    t.Ingredient.Restore(t.IngredientQuantity * item.Quantity);
            }
        }

        _audit.Log("OrderCancel", nameof(Order), order.Id, new { State = before }, new { order.State }, order.CancelReason);
        await _db.SaveChangesAsync(ct);
        await _notifier.OrderChangedAsync(order.Id, order.TableSessionId, NotifierEvents.OrderStateChanged, ct);
        return await GetOrderAsync(order.Id, ct);
    }

    private async Task<Order> LoadOrderForTransitionAsync(Guid orderId, Guid? expectedVersion,
        CancellationToken ct, bool includeItems = false)
    {
        IQueryable<Order> q = _db.Orders;
        if (includeItems) q = q.Include(o => o.Items).ThenInclude(i => i.Toppings);

        var order = await q.FirstOrDefaultAsync(o => o.Id == orderId, ct)
                    ?? throw new NotFoundException("Đơn hàng", orderId);

        var session = await _db.TableSessions.AsNoTracking()
                          .FirstOrDefaultAsync(s => s.Id == order.TableSessionId, ct);
        if (session?.Status == SessionStatus.Closed)
            throw new BusinessRuleException(ErrorCodes.SessionNotOpen, "Phiên bàn đã đóng, không thể thao tác đơn.");

        order.EnsureVersion(expectedVersion);
        return order;
    }

    private async Task<OrderDto?> FindByIdempotencyAsync(Guid sessionId, string key, CancellationToken ct)
    {
        var order = await _db.Orders.AsNoTracking()
            .Include(o => o.Items).ThenInclude(i => i.Toppings)
            .FirstOrDefaultAsync(o => o.TableSessionId == sessionId && o.IdempotencyKey == key, ct);
        return order is null ? null : (await MapOrdersAsync([order], ct))[0];
    }

    private async Task<IReadOnlyList<OrderDto>> MapOrdersAsync(IReadOnlyList<Order> orders, CancellationToken ct)
    {
        if (orders.Count == 0) return [];

        var sessionIds = orders.Select(o => o.TableSessionId).Distinct().ToList();
        var tableBySession = await _db.TableSessions.AsNoTracking()
            .Include(s => s.Table)
            .Where(s => sessionIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Table?.Number ?? "", ct);

        var userIds = orders.Select(o => o.CreatedByUserId).Distinct().ToList();
        var users = await _db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Username, ct);

        return orders.Select(o => new OrderDto(
            o.Id, o.TableSessionId, tableBySession.GetValueOrDefault(o.TableSessionId, ""),
            o.State, o.Note, o.CreatedAt, users.GetValueOrDefault(o.CreatedByUserId, ""),
            o.UpdatedAt, o.CancelReason, o.Items.Select(OrderItemDto.From).ToList(),
            o.Total, o.Version)).ToList();
    }
}
