import React, { useEffect, useState } from 'react';
import {
  menuApi,
  type CategoryDto,
  type IngredientDto,
  type ProductDto,
  type ProductStatus,
  type ToppingDto,
} from '../../api/menuApi';
import { formatVnd } from '../../api/http';
import { useAuth } from '../auth/AuthContext';

export function MenuManagePage() {
  const { user } = useAuth();
  const isAdmin = user?.role === 'Admin';

  const [tab, setTab] = useState<'menu' | 'ingredients'>('menu');
  const [products, setProducts] = useState<ProductDto[]>([]);
  const [categories, setCategories] = useState<CategoryDto[]>([]);
  const [toppings, setToppings] = useState<ToppingDto[]>([]);
  const [ingredients, setIngredients] = useState<IngredientDto[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Form thêm món (chỉ Admin)
  const [name, setName] = useState('');
  const [catId, setCatId] = useState('');
  const [price, setPrice] = useState('35000');
  const [sizeName, setSizeName] = useState('M');

  // Form thêm nguyên liệu (chỉ Admin)
  const [ingName, setIngName] = useState('');
  const [ingUnit, setIngUnit] = useState('g');
  const [ingStock, setIngStock] = useState('500');
  const [ingThreshold, setIngThreshold] = useState('100');
  const [ingAlt, setIngAlt] = useState('');

  async function load() {
    try {
      const [p, c, t, ing] = await Promise.all([
        menuApi.getProducts(),
        menuApi.getCategories(),
        menuApi.getToppings(),
        menuApi.getIngredients(),
      ]);
      setProducts(p);
      setCategories(c);
      setToppings(t);
      setIngredients(ing);
      if (!catId && c[0]) setCatId(c[0].id);
    } catch (e: any) {
      setError(e.message);
    }
  }

  useEffect(() => {
    load();
  }, []);

  async function changeStatus(p: ProductDto, status: ProductStatus) {
    setError(null);
    setNotice(null);
    try {
      await menuApi.changeStatus(p.id, status);
      load();
    } catch (e: any) {
      setError(e.message);
    }
  }

  async function addProduct(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      await menuApi.createProduct({
        categoryId: catId,
        name,
        description: null,
        trackStock: false,
        initialStock: null,
        sizes: [{ name: sizeName, price: Number(price), isActive: true }],
        toppingIds: toppings.filter((t) => t.isActive).map((t) => t.id),
      });
      setName('');
      setNotice('Đã thêm món mới vào thực đơn.');
      load();
    } catch (e: any) {
      setError(e.message);
    }
  }

  async function addIngredient(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      await menuApi.createIngredient({
        name: ingName,
        unit: ingUnit,
        initialStock: Number(ingStock),
        lowStockThreshold: Number(ingThreshold),
        suggestedAlternative: ingAlt.trim() || null,
      });
      setIngName('');
      setIngAlt('');
      setNotice('Đã thêm nguyên liệu mới.');
      load();
    } catch (e: any) {
      setError(e.message);
    }
  }

  async function adjustIngredient(ing: IngredientDto) {
    const deltaStr = window.prompt(
      `Nhập số lượng thay đổi cho "${ing.name}" (hiện còn ${ing.stockQuantity} ${ing.unit}, dùng số âm để trừ):`
    );
    if (!deltaStr) return;
    const reason = window.prompt('Nhập lý do nhập/chỉnh kho (3–200 ký tự):', 'Nhập thêm hàng');
    if (!reason) return;
    setError(null);
    setNotice(null);
    try {
      await menuApi.adjustIngredientStock(ing.id, Number(deltaStr), reason);
      setNotice(`Đã cập nhật tồn kho nguyên liệu "${ing.name}".`);
      load();
    } catch (e: any) {
      setError(e.message);
    }
  }

  async function editAlternative(ing: IngredientDto) {
    const alt = window.prompt(
      `Nhập gợi ý nguyên liệu thay thế khi "${ing.name}" hết:`,
      ing.suggestedAlternative ?? ''
    );
    if (alt === null) return;
    setError(null);
    try {
      await menuApi.updateIngredient(ing.id, {
        name: ing.name,
        unit: ing.unit,
        lowStockThreshold: ing.lowStockThreshold,
        suggestedAlternative: alt.trim() || null,
      });
      load();
    } catch (e: any) {
      setError(e.message);
    }
  }

  async function reportOut(ing: IngredientDto) {
    const reason = window.prompt(
      `Báo HẾT nguyên liệu "${ing.name}" (tồn sẽ về 0 ${ing.unit}). Nhập lý do (3–200 ký tự):`,
      'Hết hàng tại quầy pha chế'
    );
    if (!reason) return;
    setError(null);
    setNotice(null);
    try {
      const updated = await menuApi.reportIngredientOut(ing.id, reason);
      const hint = updated.suggestedAlternative
        ? ` Gợi ý thay thế cho khách: ${updated.suggestedAlternative}.`
        : '';
      setNotice(`Đã báo HẾT "${ing.name}" (tồn về 0 ${ing.unit}).${hint}`);
      load();
    } catch (e: any) {
      setError(e.message);
    }
  }

  async function reportLow(ing: IngredientDto) {
    const reason = window.prompt(
      `Báo SẮP HẾT nguyên liệu "${ing.name}" (hiện còn ${ing.stockQuantity} ${ing.unit}). Nhập ghi chú:`,
      'Sắp hết, cần nhập thêm'
    );
    if (!reason) return;
    setError(null);
    setNotice(null);
    try {
      await menuApi.reportIngredientLow(ing.id, reason);
      setNotice(`Đã gửi báo SẮP HẾT "${ing.name}" cho Quản trị.`);
      load();
    } catch (e: any) {
      setError(e.message);
    }
  }

  const outIngredients = ingredients.filter((i) => i.status === 'OutOfStock');
  const lowIngredients = ingredients.filter((i) => i.status === 'LowStock');

  return (
    <div>
      <div className="page-header">
        <h1>Thực đơn &amp; Kho nguyên liệu</h1>
        <div className="row">
          <button
            className={`btn btn-sm ${tab === 'menu' ? 'btn-primary' : ''}`}
            onClick={() => setTab('menu')}
          >
            Thực đơn (theo món)
          </button>
          <button
            className={`btn btn-sm ${tab === 'ingredients' ? 'btn-primary' : ''}`}
            onClick={() => setTab('ingredients')}
          >
            Kho nguyên liệu ({ingredients.length})
            {outIngredients.length + lowIngredients.length > 0 &&
              ` · ⚠ ${outIngredients.length + lowIngredients.length}`}
          </button>
          <button className="btn btn-sm" onClick={load}>Làm mới</button>
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}
      {notice && <div className="alert alert-ok">{notice}</div>}

      {outIngredients.length > 0 && (
        <div className="alert alert-error">
          <strong>Nguyên liệu đã hết ({outIngredients.length}):</strong>{' '}
          {outIngredients.map((i) => (
            <span key={i.id} style={{ marginRight: 12 }}>
              <b>{i.name}</b>
              {i.suggestedAlternative ? ` (gợi ý thay thế: ${i.suggestedAlternative})` : ''}
            </span>
          ))}
        </div>
      )}

      {lowIngredients.length > 0 && (
        <div className="alert alert-warn">
          <strong>Nguyên liệu sắp hết ({lowIngredients.length}):</strong>{' '}
          {lowIngredients
            .map((i) => `${i.name} (còn ${i.stockQuantity} ${i.unit})`)
            .join(' · ')}
        </div>
      )}

      {tab === 'menu' && (
        <>
          {isAdmin && (
            <form className="card row" onSubmit={addProduct}>
              <strong>Thêm món (tính theo món):</strong>
              <select value={catId} onChange={(e) => setCatId(e.target.value)} required>
                {categories.map((c) => (
                  <option key={c.id} value={c.id}>{c.name}</option>
                ))}
              </select>
              <input value={name} onChange={(e) => setName(e.target.value)} placeholder="Tên món" required />
              <input value={sizeName} onChange={(e) => setSizeName(e.target.value)} style={{ width: 65 }} placeholder="Size" required />
              <input type="number" min={1000} value={price} onChange={(e) => setPrice(e.target.value)} style={{ width: 110 }} placeholder="Giá" required />
              <button className="btn btn-primary btn-sm">Thêm món</button>
            </form>
          )}

          <div className="card">
            <table>
              <thead>
                <tr>
                  <th>Món</th>
                  <th>Danh mục</th>
                  <th>Kích cỡ &amp; Giá</th>
                  <th>Định mức nguyên liệu</th>
                  <th>Trạng thái</th>
                  <th>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {products.map((p) => (
                  <tr key={p.id}>
                    <td><strong>{p.name}</strong></td>
                    <td>{p.categoryName}</td>
                    <td>{p.sizes.map((s) => `${s.name}: ${formatVnd(s.price)}`).join(' · ')}</td>
                    <td className="muted">
                      {p.ingredients && p.ingredients.length > 0
                        ? p.ingredients.map((r) => `${r.ingredientName} (${r.quantityPerUnit} ${r.unit})`).join(', ')
                        : '—'}
                    </td>
                    <td>
                      <span className={`badge ${p.status === 'Active' ? 'badge-empty' : p.status === 'OutOfStock' ? 'badge-preparing' : 'badge-cancelled'}`}>
                        {p.status === 'Active' ? 'Đang bán' : p.status === 'OutOfStock' ? 'Tạm hết' : 'Ngừng bán'}
                      </span>
                    </td>
                    <td>
                      <div className="row">
                        {p.status === 'Active' && (
                          <button className="btn btn-sm" onClick={() => changeStatus(p, 'OutOfStock')}>Báo hết món</button>
                        )}
                        {p.status === 'OutOfStock' && (
                          <button className="btn btn-ok btn-sm" onClick={() => changeStatus(p, 'Active')}>Mở bán</button>
                        )}
                        {isAdmin && p.status !== 'Discontinued' && (
                          <button className="btn btn-danger btn-sm" onClick={() => changeStatus(p, 'Discontinued')}>Ngừng bán</button>
                        )}
                        {isAdmin && p.status === 'Discontinued' && (
                          <button className="btn btn-sm" onClick={() => changeStatus(p, 'Active')}>Bán lại</button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}

      {tab === 'ingredients' && (
        <>
          {isAdmin ? (
            <form className="card row" onSubmit={addIngredient}>
              <strong>Thêm nguyên liệu (Admin):</strong>
              <input value={ingName} onChange={(e) => setIngName(e.target.value)} placeholder="Tên (vd: Sữa tươi, Trân châu)" required />
              <select value={ingUnit} onChange={(e) => setIngUnit(e.target.value)}>
                <option value="lít">lít</option>
                <option value="ml">ml</option>
                <option value="g">g (gam)</option>
                <option value="kg">kg</option>
                <option value="phần">phần</option>
                <option value="gói">gói</option>
                <option value="quả">quả</option>
              </select>
              <input type="number" step="any" min={0} value={ingStock} onChange={(e) => setIngStock(e.target.value)} style={{ width: 95 }} placeholder="Tồn đầu" required />
              <input type="number" step="any" min={0} value={ingThreshold} onChange={(e) => setIngThreshold(e.target.value)} style={{ width: 95 }} placeholder="Ngưỡng báo" required />
              <input value={ingAlt} onChange={(e) => setIngAlt(e.target.value)} placeholder="Gợi ý thay thế khi hết" style={{ minWidth: 180 }} />
              <button className="btn btn-primary btn-sm">Thêm nguyên liệu</button>
            </form>
          ) : (
            <div className="card muted">
              Nhân viên có thể xem tồn kho và <b>Báo hết / Báo sắp hết nguyên liệu</b>. Chỉ Quản trị mới có quyền thêm nguyên liệu hoặc nhập kho.
            </div>
          )}

          <div className="card">
            <table>
              <thead>
                <tr>
                  <th>Nguyên liệu</th>
                  <th>Tồn kho</th>
                  <th>Ngưỡng sắp hết</th>
                  <th>Trạng thái</th>
                  <th>Gợi ý thay thế khi hết</th>
                  <th>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {ingredients.map((i) => (
                  <tr key={i.id}>
                    <td>
                      <strong>{i.name}</strong>
                      {i.reportNote && <div className="muted">Ghi chú: {i.reportNote}</div>}
                    </td>
                    <td>
                      <strong style={{ color: i.status === 'OutOfStock' ? 'var(--danger)' : i.status === 'LowStock' ? '#b45309' : 'inherit' }}>
                        {i.stockQuantity} {i.unit}
                      </strong>
                    </td>
                    <td>{i.lowStockThreshold} {i.unit}</td>
                    <td>
                      <span className={`badge ${i.status === 'Available' ? 'badge-empty' : i.status === 'LowStock' ? 'badge-preparing' : 'badge-cancelled'}`}>
                        {i.status === 'Available' ? 'Còn đủ' : i.status === 'LowStock' ? 'Sắp hết' : 'Hết hàng'}
                      </span>
                    </td>
                    <td>{i.suggestedAlternative || '—'}</td>
                    <td>
                      <div className="row">
                        {i.status !== 'OutOfStock' && (
                          <button className="btn btn-danger btn-sm" onClick={() => reportOut(i)}>Báo hết</button>
                        )}
                        {i.status === 'Available' && (
                          <button className="btn btn-warn btn-sm" onClick={() => reportLow(i)}>Báo sắp hết</button>
                        )}
                        {isAdmin && (
                          <>
                            <button className="btn btn-primary btn-sm" onClick={() => adjustIngredient(i)}>Nhập/chỉnh kho</button>
                            <button className="btn btn-sm" onClick={() => editAlternative(i)}>Sửa gợi ý</button>
                          </>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </div>
  );
}
