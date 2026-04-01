import { useState, useEffect } from 'react';
import axios from 'axios';
import './ProductSubstitutionConfig.css';

interface SubstitutionGroup {
  groupId: number;
  groupName: string;
  items: SubstitutionGroupItem[];
}

interface SubstitutionGroupItem {
  id: number;
  productId: string;
  variationId?: string;
  quantity: number;
}

interface Product {
  id: string;
  name: string;
  code?: string;
  price?: number;
  variations?: ProductVariation[];
}

interface ProductVariation {
  id: string;
  name: string;
  productId: string;
}

const SubstitutionGroupConfig = () => {
  const [groups, setGroups] = useState<SubstitutionGroup[]>([]);
  const [products, setProducts] = useState<Product[]>([]);
  const [loading, setLoading] = useState(false);
  const [showModal, setShowModal] = useState(false);
  const [editingGroup, setEditingGroup] = useState<SubstitutionGroup | null>(null);
  
  // Form state
  const [formData, setFormData] = useState({
    groupName: '',
    items: [{
      productId: '',
      variationId: '',
      quantity: 1
    }]
  });

  useEffect(() => {
    fetchGroups();
    fetchProducts();
  }, []);

  const fetchGroups = async () => {
    try {
      setLoading(true);
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/substitution-groups` : '/api/reports/substitution-groups';
      console.log('🔍 [SubstitutionGroupConfig] Fetching groups from:', url);
      const response = await axios.get(url);
      
      console.log('🔍 [SubstitutionGroupConfig] Groups response:', response.data);
      console.log('🔍 [SubstitutionGroupConfig] Response keys:', Object.keys(response.data || {}));
      
      // Handle cả PascalCase (Success, Data) và camelCase (success, data)
      const isSuccess = response.data?.Success || response.data?.success;
      const data = response.data?.Data || response.data?.data;
      
      console.log('🔍 [SubstitutionGroupConfig] isSuccess:', isSuccess, 'data type:', Array.isArray(data) ? 'Array' : typeof data, 'data length:', Array.isArray(data) ? data.length : 'N/A');
      
      if (response.data && isSuccess && data && Array.isArray(data)) {
        console.log('🔍 [SubstitutionGroupConfig] Processing', data.length, 'groups...');
        const mappedGroups = data.map((g: any) => {
          const group = {
            groupId: g.GroupId || g.groupId || g.Id || g.id,
            groupName: g.GroupName || g.groupName || '',
            items: (g.Items || g.items || []).map((item: any) => ({
              id: item.Id || item.id,
              productId: item.ProductId || item.productId || '',
              variationId: item.VariationId || item.variationId,
              quantity: item.Quantity || item.quantity || 1
            }))
          };
          console.log('🔍 [SubstitutionGroupConfig] Mapped group:', group);
          return group;
        });
        console.log('✅ [SubstitutionGroupConfig] Mapped groups:', mappedGroups);
        setGroups(mappedGroups);
      } else {
        console.warn('⚠️ [SubstitutionGroupConfig] Unexpected response format:', {
          hasResponse: !!response.data,
          isSuccess,
          hasData: !!data,
          isArray: Array.isArray(data),
          responseData: response.data
        });
        setGroups([]);
      }
    } catch (error: any) {
      console.error('❌ Lỗi khi load groups:', error);
      alert('Lỗi khi load nhóm thuốc thay thế: ' + (error.response?.data?.Message || error.message));
      setGroups([]);
    } finally {
      setLoading(false);
    }
  };

  const fetchProducts = async () => {
    try {
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl
        ? `${apiBaseUrl}/api/reports/products?filterComposite=false`
        : '/api/reports/products?filterComposite=false';
      console.log('🔍 [SubstitutionGroupConfig] Fetching products from:', url);
      const response = await axios.get(url);
      
      console.log('🔍 [SubstitutionGroupConfig] Response data:', response.data);
      
      const productsData = response.data?.Products || response.data?.products || [];
      
      console.log('🔍 [SubstitutionGroupConfig] Products data:', productsData);
      console.log('🔍 [SubstitutionGroupConfig] Products count:', productsData.length);
      
      if (Array.isArray(productsData) && productsData.length > 0) {
        const mappedProducts: Product[] = productsData.map((p: any) => {
          const productId = p.Id || p.id || p.ProductId || p.productId || '';
          const productName = p.Name || p.name || '';
          const productCode = p.Code || p.code || '';
          const productPrice = p.Price || p.price || 0;
          
          const variations: ProductVariation[] = [];
          if (p.Variations && Array.isArray(p.Variations)) {
            p.Variations.forEach((v: any) => {
              variations.push({
                id: v.Id || v.id || '',
                name: v.Name || v.name || '',
                productId: productId
              });
            });
          }
          
          return {
            id: productId,
            name: productName,
            code: productCode,
            price: productPrice,
            variations: variations
          };
        });
        
        console.log('✅ [SubstitutionGroupConfig] Mapped products:', mappedProducts);
        setProducts(mappedProducts);
      } else {
        console.warn('⚠️ [SubstitutionGroupConfig] Không có products nào trong response');
        setProducts([]);
      }
    } catch (error: any) {
      console.error('❌ Lỗi khi load products:', error);
      console.error('❌ Error response:', error.response?.data);
      alert('Lỗi khi load sản phẩm: ' + (error.response?.data?.Error || error.message));
      setProducts([]);
    }
  };

  const formatCurrency = (value: number | undefined): string => {
    if (value === undefined || value === null) return '';
    return new Intl.NumberFormat('vi-VN').format(value);
  };

  const handleOpenModal = (group?: SubstitutionGroup) => {
    if (group) {
      setEditingGroup(group);
      setFormData({
        groupName: group.groupName,
        items: group.items.map(item => ({
          productId: item.productId,
          variationId: item.variationId || '',
          quantity: item.quantity
        }))
      });
    } else {
      setEditingGroup(null);
      setFormData({
        groupName: '',
        items: [{
          productId: '',
          variationId: '',
          quantity: 1
        }]
      });
    }
    setShowModal(true);
  };

  const handleCloseModal = () => {
    setShowModal(false);
    setEditingGroup(null);
    setFormData({
      groupName: '',
      items: [{
        productId: '',
        variationId: '',
        quantity: 1
      }]
    });
  };

  const addItem = () => {
    setFormData({
      ...formData,
      items: [...formData.items, {
        productId: '',
        variationId: '',
        quantity: 1
      }]
    });
  };

  const removeItem = (index: number) => {
    if (formData.items.length > 1) {
      setFormData({
        ...formData,
        items: formData.items.filter((_, i) => i !== index)
      });
    }
  };

  const updateItem = (index: number, field: string, value: any) => {
    const newItems = [...formData.items];
    newItems[index] = { ...newItems[index], [field]: value };
    // Nếu thay đổi productId, reset variationId
    if (field === 'productId') {
      newItems[index].variationId = '';
    }
    setFormData({ ...formData, items: newItems });
  };

  const handleSave = async () => {
    try {
      if (!formData.groupName) {
        alert('Vui lòng nhập tên nhóm');
        return;
      }

      const invalidItems = formData.items.filter(item => !item.productId);
      if (invalidItems.length > 0) {
        alert('Vui lòng chọn đầy đủ thuốc cho tất cả các mục');
        return;
      }

      console.log('🔍 [SubstitutionGroupConfig] Saving with data:', formData);

      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      
      if (editingGroup) {
        // Update
        const url = apiBaseUrl 
          ? `${apiBaseUrl}/api/reports/substitution-groups/${editingGroup.groupId}`
          : `/api/reports/substitution-groups/${editingGroup.groupId}`;
        await axios.put(url, {
          groupName: formData.groupName,
          items: formData.items.map(item => ({
            productId: item.productId,
            variationId: item.variationId || null,
            quantity: item.quantity
          }))
        });
        alert('Cập nhật nhóm thuốc thay thế thành công');
      } else {
        // Create
        const url = apiBaseUrl 
          ? `${apiBaseUrl}/api/reports/substitution-groups`
          : '/api/reports/substitution-groups';
        await axios.post(url, {
          groupName: formData.groupName,
          items: formData.items.map(item => ({
            productId: item.productId,
            variationId: item.variationId || null,
            quantity: item.quantity
          }))
        });
        alert(`Tạo nhóm thuốc thay thế thành công với ${formData.items.length} thuốc`);
      }
      
      handleCloseModal();
      fetchGroups();
    } catch (error: any) {
      console.error('❌ Lỗi khi lưu group:', error);
      alert('Lỗi: ' + (error.response?.data?.Message || error.message));
    }
  };

  const handleDelete = async (groupId: number) => {
    if (!confirm('Bạn có chắc chắn muốn xóa nhóm thuốc thay thế này?')) {
      return;
    }

    try {
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl 
        ? `${apiBaseUrl}/api/reports/substitution-groups/${groupId}`
        : `/api/reports/substitution-groups/${groupId}`;
      await axios.delete(url);
      alert('Xóa nhóm thuốc thay thế thành công');
      fetchGroups();
    } catch (error: any) {
      console.error('❌ Lỗi khi xóa group:', error);
      alert('Lỗi: ' + (error.response?.data?.Message || error.message));
    }
  };

  const getProductName = (productId: string) => {
    if (!productId) return 'N/A';
    const product = products.find(p => p.id === productId);
    const name = product?.name || productId;
    const code = product?.code;
    if (!product && products.length > 0) {
      console.warn(`⚠️ [SubstitutionGroupConfig] Không tìm thấy product với ID: ${productId}, products.length = ${products.length}`);
    }
    return code ? `${name} - ${code}` : name;
  };

  const getVariationName = (productId: string, variationId?: string) => {
    if (!variationId) return '';
    const product = products.find(p => p.id === productId);
    const variation = product?.variations?.find(v => v.id === variationId);
    return variation?.name || variationId;
  };

  const getItemSortKey = (item: SubstitutionGroupItem) => {
    const base = getProductName(item.productId);
    const variation = item.variationId ? getVariationName(item.productId, item.variationId) : '';
    return `${base}${variation ? ` (${variation})` : ''}`;
  };

  return (
    <div className="product-substitution-container">
      <div className="substitution-table-container">
        <div className="product-substitution-header">
          <h2>Cấu Hình Nhóm Thuốc Thay Thế</h2>
          <button
            onClick={() => handleOpenModal()}
            className="add-substitution-btn"
          >
            <span>+</span> Thêm Nhóm Thuốc Thay Thế
          </button>
        </div>

        <div className="overflow-x-auto">
          <table className="substitution-table">
            <thead>
              <tr>
                <th>Tên Nhóm</th>
                <th>Danh Sách Thuốc</th>
                <th>Thao Tác</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <tr>
                  <td colSpan={3}>
                    <div className="loading-state">
                      <div className="loading-spinner"></div>
                      <div>Đang tải...</div>
                    </div>
                  </td>
                </tr>
              ) : groups.length === 0 ? (
                <tr>
                  <td colSpan={3}>
                    <div className="empty-state">
                      <div className="empty-state-icon">💊</div>
                      <div className="empty-state-text">Chưa có nhóm thuốc thay thế nào</div>
                      <div className="empty-state-hint">Nhấn "Thêm Nhóm Thuốc Thay Thế" để tạo mới</div>
                    </div>
                  </td>
                </tr>
              ) : (
                groups.map((group) => (
                  <tr key={group.groupId}>
                    <td>
                      <div className="product-name" style={{ fontWeight: '700', fontSize: '16px' }}>
                        {group.groupName}
                      </div>
                    </td>
                    <td>
                      <div style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
                        {[...group.items]
                          .sort((a, b) => getItemSortKey(a).localeCompare(getItemSortKey(b), 'vi', { sensitivity: 'base' }))
                          .map((item, idx) => (
                          <div key={idx} style={{ 
                            padding: '8px',
                            backgroundColor: '#f3f4f6',
                            borderRadius: '4px',
                            fontSize: '14px'
                          }}>
                            <span style={{ fontWeight: '600' }}>
                              {getProductName(item.productId)}
                            </span>
                            {item.variationId && (
                              <span style={{ color: '#6b7280', marginLeft: '8px' }}>
                                ({getVariationName(item.productId, item.variationId)})
                              </span>
                            )}
                            {item.quantity > 1 && (
                              <span style={{ color: '#3b82f6', marginLeft: '8px' }}>
                                x{item.quantity}
                              </span>
                            )}
                          </div>
                        ))}
                      </div>
                    </td>
                    <td>
                      <div className="action-buttons">
                        <button
                          onClick={() => handleOpenModal(group)}
                          className="edit-btn"
                        >
                          ✏️ Sửa
                        </button>
                        <button
                          onClick={() => handleDelete(group.groupId)}
                          className="delete-btn"
                        >
                          🗑️ Xóa
                        </button>
                      </div>
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Modal */}
      {showModal && (
        <div className="substitution-modal-overlay" onClick={handleCloseModal}>
          <div className="substitution-modal" onClick={(e) => e.stopPropagation()} style={{ maxWidth: '800px' }}>
            <div className="modal-header">
              <h3>
                {editingGroup ? 'Sửa Nhóm Thuốc Thay Thế' : 'Thêm Nhóm Thuốc Thay Thế'}
              </h3>
            </div>
            
            <div className="modal-form">
              <div className="form-group">
                <label>
                  Tên Nhóm <span className="required">*</span>
                </label>
                <input
                  type="text"
                  value={formData.groupName}
                  onChange={(e) => setFormData({ ...formData, groupName: e.target.value })}
                  placeholder="Ví dụ: Nhóm thuốc A, B, C, D"
                />
              </div>
              
              <div style={{ marginTop: '24px' }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '12px' }}>
                  <label style={{ fontWeight: '600', color: '#374151', fontSize: '14px' }}>
                    Danh Sách Thuốc Trong Nhóm <span className="required">*</span>
                  </label>
                  <button
                    type="button"
                    onClick={addItem}
                    style={{
                      padding: '6px 12px',
                      backgroundColor: '#10b981',
                      color: 'white',
                      border: 'none',
                      borderRadius: '6px',
                      cursor: 'pointer',
                      fontSize: '14px',
                      fontWeight: '500'
                    }}
                  >
                    + Thêm Thuốc
                  </button>
                </div>
                
                {formData.items.map((item, index) => (
                  <div key={index} style={{ 
                    border: '1px solid #e5e7eb', 
                    borderRadius: '8px', 
                    padding: '16px', 
                    marginBottom: '12px',
                    backgroundColor: '#f9fafb'
                  }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '12px' }}>
                      <span style={{ fontWeight: '600', color: '#374151' }}>Thuốc #{index + 1}</span>
                      {formData.items.length > 1 && (
                        <button
                          type="button"
                          onClick={() => removeItem(index)}
                          style={{
                            padding: '4px 8px',
                            backgroundColor: '#ef4444',
                            color: 'white',
                            border: 'none',
                            borderRadius: '4px',
                            cursor: 'pointer',
                            fontSize: '12px'
                          }}
                        >
                          Xóa
                        </button>
                      )}
                    </div>
                    
                    <div className="form-row">
                      <div className="form-group">
                        <label>
                          Thuốc <span className="required">*</span>
                        </label>
                        <select
                          value={item.productId}
                          onChange={(e) => updateItem(index, 'productId', e.target.value)}
                        >
                          <option value="">-- Chọn sản phẩm --</option>
                          {[...products]
                            .sort((a, b) => {
                              const aKey = `${a.name}${a.code ? ` - ${a.code}` : ''}`;
                              const bKey = `${b.name}${b.code ? ` - ${b.code}` : ''}`;
                              return aKey.localeCompare(bKey, 'vi', { sensitivity: 'base' });
                            })
                            .map((p) => (
                            <option key={p.id} value={p.id}>
                              {p.name}{p.code ? ` - ${p.code}` : ''}{p.price !== undefined ? ` - ${formatCurrency(p.price)}` : ''}
                            </option>
                          ))}
                        </select>
                      </div>
                      
                      <div className="form-group">
                        <label>Biến Thể</label>
                        <select
                          value={item.variationId}
                          onChange={(e) => updateItem(index, 'variationId', e.target.value)}
                          disabled={!item.productId}
                        >
                          <option value="">-- Tất cả biến thể --</option>
                          {products
                            .find(p => p.id === item.productId)
                            ?.variations?.map((v) => (
                              <option key={v.id} value={v.id}>
                                {v.name}
                              </option>
                            ))}
                        </select>
                      </div>
                    </div>
                    
                    <div className="form-group">
                      <label>
                        Số Lượng Quy Đổi <span className="required">*</span>
                      </label>
                      <input
                        type="number"
                        min="1"
                        value={item.quantity}
                        onChange={(e) => updateItem(index, 'quantity', parseInt(e.target.value) || 1)}
                        placeholder="Mặc định: 1"
                      />
                    </div>
                  </div>
                ))}
              </div>
            </div>
            
            <div className="modal-actions">
              <button
                onClick={handleCloseModal}
                className="cancel-btn"
              >
                Hủy
              </button>
              <button
                onClick={handleSave}
                className="save-btn"
              >
                {editingGroup ? 'Cập Nhật' : 'Tạo Mới'}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};

export default SubstitutionGroupConfig;

