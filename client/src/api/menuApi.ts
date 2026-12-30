import { api } from './http';

export type ProductStatus = 'Active' | 'OutOfStock' | 'Discontinued';
export type IngredientStockStatus = 'Available' | 'LowStock' | 'OutOfStock';

export interface CategoryDto {
  id: string;
  name: string;
  sortOrder: number;
  isActive: boolean;
  productCount: number;
}

export interface ToppingDto {
  id: string;
  name: string;
  price: number;
  isActive: boolean;
  ingredientId?: string | null;
  ingredientStatus?: IngredientStockStatus | null;
  ingredientStock?: number | null;
  ingredientUnit?: string | null;
  suggestedAlternative?: string | null;
}

export interface IngredientDto {
  id: string;
  name: string;
  unit: string;
  stockQuantity: number;
  lowStockThreshold: number;
  status: IngredientStockStatus;
  suggestedAlternative: string | null;
  isLowStockReported: boolean;
  reportNote: string | null;
  version: string;
}

export interface ProductIngredientDto {
  ingredientId: string;
  ingredientName: string;
  unit: string;
  quantityPerUnit: number;
  currentStock: number;
  status: IngredientStockStatus;
  suggestedAlternative: string | null;
}

export interface ProductSizeDto {
  id: string;
  name: string;
  price: number;
  isActive: boolean;
}

export interface ProductDto {
  id: string;
  categoryId: string;
  categoryName: string;
  name: string;
  description: string | null;
  status: ProductStatus;
  trackStock: boolean;
  stockQuantity: number | null;
  sizes: ProductSizeDto[];
  toppings: ToppingDto[];
  ingredients?: ProductIngredientDto[];
  version: string;
}

export interface MenuCategoryDto {
  id: string;
  name: string;
  products: ProductDto[];
}

export const menuApi = {
  getCounterMenu: () => api<MenuCategoryDto[]>('/api/menu'),
  getCategories: () => api<CategoryDto[]>('/api/categories'),
  createCategory: (name: string, sortOrder: number) =>
    api<CategoryDto>('/api/categories', { method: 'POST', body: JSON.stringify({ name, sortOrder, isActive: true }) }),
  getProducts: (search?: string) =>
    api<ProductDto[]>(`/api/products${search ? `?search=${encodeURIComponent(search)}` : ''}`),
  createProduct: (payload: {
    categoryId: string;
    name: string;
    description: string | null;
    trackStock: boolean;
    initialStock: number | null;
    sizes: { id?: string | null; name: string; price: number; isActive: boolean }[];
    toppingIds: string[];
  }) => api<ProductDto>('/api/products', { method: 'POST', body: JSON.stringify(payload) }),
  changeStatus: (id: string, status: ProductStatus) =>
    api<ProductDto>(`/api/products/${id}/status`, { method: 'PATCH', body: JSON.stringify({ status }) }),
  adjustStock: (id: string, delta: number, reason: string) =>
    api<ProductDto>(`/api/products/${id}/stock-adjustments`, {
      method: 'POST',
      body: JSON.stringify({ delta, reason }),
    }),
  getToppings: () => api<ToppingDto[]>('/api/toppings'),
  createTopping: (name: string, price: number) =>
    api<ToppingDto>('/api/toppings', { method: 'POST', body: JSON.stringify({ name, price, isActive: true }) }),

  // ── Kho nguyên liệu riêng ───────────────────────────────────────────────
  getIngredients: () => api<IngredientDto[]>('/api/ingredients'),
  createIngredient: (payload: {
    name: string;
    unit: string;
    initialStock: number;
    lowStockThreshold: number;
    suggestedAlternative: string | null;
  }) => api<IngredientDto>('/api/ingredients', { method: 'POST', body: JSON.stringify(payload) }),
  updateIngredient: (
    id: string,
    payload: { name: string; unit: string; lowStockThreshold: number; suggestedAlternative: string | null }
  ) => api<IngredientDto>(`/api/ingredients/${id}`, { method: 'PUT', body: JSON.stringify(payload) }),
  adjustIngredientStock: (id: string, delta: number, reason: string) =>
    api<IngredientDto>(`/api/ingredients/${id}/stock-adjustments`, {
      method: 'POST',
      body: JSON.stringify({ delta, reason }),
    }),
  reportIngredientOut: (id: string, reason: string) =>
    api<IngredientDto>(`/api/ingredients/${id}/report-out`, {
      method: 'POST',
      body: JSON.stringify({ reason }),
    }),
  reportIngredientLow: (id: string, reason: string) =>
    api<IngredientDto>(`/api/ingredients/${id}/report-low`, {
      method: 'POST',
      body: JSON.stringify({ reason }),
    }),
};
