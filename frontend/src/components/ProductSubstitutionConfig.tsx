import { useState, useEffect } from 'react';
import axios from 'axios';
import './ProductSubstitutionConfig.css';

interface ProductSubstitution {
  id: number;
  sourceProductId: string;
  sourceVariationId?: string;
  sourceQuantity: number;
  targetProductId: string;
  targetVariationId?: string;
  targetQuantity: number;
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

const ProductSubstitutionConfig = () => {
  const [substitutions, setSubstitutions] = useState<ProductSubstitution[]>([]);
  const [products, setProducts] = useState<Product[]>([]);
  const [loading, setLoading] = useState(false);
  const [showModal, setShowModal] = useState(false);
  const [editingSubstitution, setEditingSubstitution] = useState<ProductSubstitution | null>(null);
  
  // Form state - hỗ trợ nhiều target cho một source
  const [formData, setFormData] = useState({
    sourceProductId: '',
    sourceVariationId: '',
    sourceQuantity: 1,
    targets: [{ // Mảng các target
      targetProductId: '',
      targetVariationId: '',
      targetQuantity: 1
    }]
  });

  useEffect(() => {
    fetchSubstitutions();
    fetchProducts();
  }, []);

  const fetchSubstitutions = async () => {
    try {
      setLoading(true);
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/product-substitutions` : '/api/reports/product-substitutions';
      console.log('🔍 [ProductSubstitutionConfig] Fetching substitutions from:', url);
      const response = await axios.get(url);
      
      console.log('🔍 [ProductSubstitutionConfig] Substitutions response:', response.data);
      
      // Backend có thể trả về { Success: true, Data: [...] } hoặc { success: true, data: [...] }
      let substitutionsData = null;
      
      if (response.data && response.data.Success && response.data.Data) {
        // Format: { Success: true, Data: [...] }
        substitutionsData = response.data.Data;
        console.log('✅ [ProductSubstitutionConfig] Found substitutions (Success/Data):', substitutionsData.length);
      } else if (response.data && response.data.success && response.data.data) {
        // Format: { success: true, data: [...] }
        substitutionsData = response.data.data;
        console.log('✅ [ProductSubstitutionConfig] Found substitutions (success/data):', substitutionsData.length);
      } else if (Array.isArray(response.data)) {
        // Format: [...] (direct array)
        substitutionsData = response.data;
        console.log('✅ [ProductSubstitutionConfig] Found substitutions (array):', substitutionsData.length);
      } else {
        console.warn('⚠️ [ProductSubstitutionConfig] Unexpected response format:', response.data);
        setSubstitutions([]);
        return;
      }
      
      if (substitutionsData && Array.isArray(substitutionsData)) {
        console.log('✅ [ProductSubstitutionConfig] Setting substitutions:', substitutionsData);
        setSubstitutions(substitutionsData);
      } else {
        console.warn('⚠️ [ProductSubstitutionConfig] Substitutions data is not an array:', substitutionsData);
        setSubstitutions([]);
      }
    } catch (error: any) {
      console.error('❌ Lỗi khi load substitutions:', error);
      console.error('❌ Error response:', error.response?.data);
      alert('Lỗi khi load thuốc thay thế: ' + (error.response?.data?.Message || error.message));
      setSubstitutions([]);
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
      console.log('🔍 [ProductSubstitutionConfig] Fetching products from:', url);
      const response = await axios.get(url);
      
      console.log('🔍 [ProductSubstitutionConfig] Response data:', response.data);
      
      // Backend trả về { Products: [...] } với cấu trúc:
      // {
      //   Id: productId,
      //   Name: productName,
      //   ProductId: productId,
      //   Price: price,
      //   Variations: [{ Id, Name, Price }]
      // }
      const productsData = response.data?.Products || response.data?.products || [];
      
      console.log('🔍 [ProductSubstitutionConfig] Products data:', productsData);
      console.log('🔍 [ProductSubstitutionConfig] Products count:', productsData.length);
      
      if (Array.isArray(productsData) && productsData.length > 0) {
        const mappedProducts: Product[] = productsData.map((p: any) => {
          const productId = p.Id || p.id || p.ProductId || p.productId || '';
          const productName = p.Name || p.name || '';
          // Mã sản phẩm: chỉ lấy từ custom_id (Code) backend trả về
          const productCode = p.Code || p.code || '';
          const productPrice = p.Price || p.price || 0;
          
          // Parse variations từ Variations array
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
        
        console.log('✅ [ProductSubstitutionConfig] Mapped products:', mappedProducts);
        setProducts(mappedProducts);
      } else {
        console.warn('⚠️ [ProductSubstitutionConfig] Không có products nào trong response');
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

  const handleOpenModal = (substitution?: ProductSubstitution) => {
    if (substitution) {
      setEditingSubstitution(substitution);
      setFormData({
        sourceProductId: substitution.sourceProductId,
        sourceVariationId: substitution.sourceVariationId || '',
        sourceQuantity: substitution.sourceQuantity,
        targets: [{
          targetProductId: substitution.targetProductId,
          targetVariationId: substitution.targetVariationId || '',
          targetQuantity: substitution.targetQuantity
        }]
      });
    } else {
      setEditingSubstitution(null);
      setFormData({
        sourceProductId: '',
        sourceVariationId: '',
        sourceQuantity: 1,
        targets: [{
          targetProductId: '',
          targetVariationId: '',
          targetQuantity: 1
        }]
      });
    }
    setShowModal(true);
  };

  const handleCloseModal = () => {
    setShowModal(false);
    setEditingSubstitution(null);
    setFormData({
      sourceProductId: '',
      sourceVariationId: '',
      sourceQuantity: 1,
      targets: [{
        targetProductId: '',
        targetVariationId: '',
        targetQuantity: 1
      }]
    });
  };

  const addTarget = () => {
    setFormData({
      ...formData,
      targets: [...formData.targets, {
        targetProductId: '',
        targetVariationId: '',
        targetQuantity: 1
      }]
    });
  };

  const removeTarget = (index: number) => {
    if (formData.targets.length > 1) {
      setFormData({
        ...formData,
        targets: formData.targets.filter((_, i) => i !== index)
      });
    }
  };

  const updateTarget = (index: number, field: string, value: any) => {
    const newTargets = [...formData.targets];
    newTargets[index] = { ...newTargets[index], [field]: value };
    // Nếu thay đổi targetProductId, reset targetVariationId
    if (field === 'targetProductId') {
      newTargets[index].targetVariationId = '';
    }
    setFormData({ ...formData, targets: newTargets });
  };

  const handleSave = async () => {
    try {
      // Validation
      if (!formData.sourceProductId) {
        alert('Vui lòng chọn thuốc gốc');
        return;
      }

      // Kiểm tra tất cả targets có đầy đủ thông tin không
      const invalidTargets = formData.targets.filter(t => !t.targetProductId);
      if (invalidTargets.length > 0) {
        alert('Vui lòng chọn đầy đủ thuốc thay thế cho tất cả các mục');
        return;
      }

      console.log('🔍 [ProductSubstitutionConfig] Saving with data:', formData);

      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      
      if (editingSubstitution) {
        // Update: xóa substitution cũ và tạo lại với tất cả targets
        const deleteUrl = apiBaseUrl 
          ? `${apiBaseUrl}/api/reports/product-substitutions/${editingSubstitution.id}`
          : `/api/reports/product-substitutions/${editingSubstitution.id}`;
        await axios.delete(deleteUrl);
        
        // Tạo lại với tất cả targets
        for (const target of formData.targets) {
          const createUrl = apiBaseUrl 
            ? `${apiBaseUrl}/api/reports/product-substitutions`
            : '/api/reports/product-substitutions';
          await axios.post(createUrl, {
            sourceProductId: formData.sourceProductId,
            sourceVariationId: formData.sourceVariationId || null,
            sourceQuantity: formData.sourceQuantity,
            targetProductId: target.targetProductId,
            targetVariationId: target.targetVariationId || null,
            targetQuantity: target.targetQuantity
          });
        }
        alert('Cập nhật thuốc thay thế thành công');
      } else {
        // Create: tạo nhiều records, mỗi target là một record
        for (const target of formData.targets) {
          const url = apiBaseUrl 
            ? `${apiBaseUrl}/api/reports/product-substitutions`
            : '/api/reports/product-substitutions';
          await axios.post(url, {
            sourceProductId: formData.sourceProductId,
            sourceVariationId: formData.sourceVariationId || null,
            sourceQuantity: formData.sourceQuantity,
            targetProductId: target.targetProductId,
            targetVariationId: target.targetVariationId || null,
            targetQuantity: target.targetQuantity
          });
        }
        alert(`Tạo thành công ${formData.targets.length} thuốc thay thế`);
      }
      
      handleCloseModal();
      fetchSubstitutions();
    } catch (error: any) {
      console.error('❌ Lỗi khi lưu substitution:', error);
      alert('Lỗi: ' + (error.response?.data?.Message || error.message));
    }
  };

  const handleDelete = async (id: number) => {
    if (!confirm('Bạn có chắc chắn muốn xóa thuốc thay thế này?')) {
      return;
    }

    try {
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl 
        ? `${apiBaseUrl}/api/reports/product-substitutions/${id}`
        : `/api/reports/product-substitutions/${id}`;
      await axios.delete(url);
      alert('Xóa thuốc thay thế thành công');
      fetchSubstitutions();
    } catch (error: any) {
      console.error('❌ Lỗi khi xóa substitution:', error);
      alert('Lỗi: ' + (error.response?.data?.Message || error.message));
    }
  };

  const getProductName = (productId: string) => {
    if (!productId) return 'N/A';
    const product = products.find(p => p.id === productId);
    const name = product?.name || productId;
    if (!product && products.length > 0) {
      console.warn(`⚠️ [ProductSubstitutionConfig] Không tìm thấy product với ID: ${productId}, products.length = ${products.length}`);
    }
    return name;
  };

  const getVariationName = (productId: string, variationId?: string) => {
    if (!variationId) return '';
    const product = products.find(p => p.id === productId);
    const variation = product?.variations?.find(v => v.id === variationId);
    return variation?.name || variationId;
  };

  return (
    <div className="product-substitution-container">
      <div className="substitution-table-container">
        <div className="product-substitution-header">
          <h2>Cấu Hình Thuốc Thay Thế</h2>
          <button
            onClick={() => handleOpenModal()}
            className="add-substitution-btn"
          >
            <span>+</span> Thêm Thuốc Thay Thế
          </button>
        </div>

        <div className="overflow-x-auto">
          <table className="substitution-table">
            <thead>
              <tr>
                <th>Thuốc Gốc</th>
                <th>Số Lượng</th>
                <th>=</th>
                <th>Thuốc Thay Thế</th>
                <th>Số Lượng</th>
                <th>Thao Tác</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <tr>
                  <td colSpan={6}>
                    <div className="loading-state">
                      <div className="loading-spinner"></div>
                      <div>Đang tải...</div>
                    </div>
                  </td>
                </tr>
              ) : substitutions.length === 0 ? (
                <tr>
                  <td colSpan={6}>
                    <div className="empty-state">
                      <div className="empty-state-icon">💊</div>
                      <div className="empty-state-text">Chưa có thuốc thay thế nào</div>
                      <div className="empty-state-hint">Nhấn "Thêm Thuốc Thay Thế" để tạo mới</div>
                    </div>
                  </td>
                </tr>
              ) : (
                substitutions.map((sub: any) => {
                  // Map từ backend format (Id, SourceProductId, etc.) sang frontend format (id, sourceProductId, etc.)
                  const mappedSub = {
                    id: sub.Id || sub.id,
                    sourceProductId: sub.SourceProductId || sub.sourceProductId,
                    sourceVariationId: sub.SourceVariationId || sub.sourceVariationId,
                    sourceQuantity: sub.SourceQuantity || sub.sourceQuantity,
                    targetProductId: sub.TargetProductId || sub.targetProductId,
                    targetVariationId: sub.TargetVariationId || sub.targetVariationId,
                    targetQuantity: sub.TargetQuantity || sub.targetQuantity
                  };
                  console.log('🔍 [ProductSubstitutionConfig] Rendering substitution:', mappedSub);
                  return (
                    <tr key={mappedSub.id}>
                      <td>
                        <div className="product-name">
                          {getProductName(mappedSub.sourceProductId)}
                        </div>
                        {mappedSub.sourceVariationId && (
                          <div className="product-variation">
                            {getVariationName(mappedSub.sourceProductId, mappedSub.sourceVariationId)}
                          </div>
                        )}
                      </td>
                      <td className="quantity-cell">{mappedSub.sourceQuantity}</td>
                      <td className="equals-cell">=</td>
                      <td>
                        <div className="product-name">
                          {getProductName(mappedSub.targetProductId)}
                        </div>
                        {mappedSub.targetVariationId && (
                          <div className="product-variation">
                            {getVariationName(mappedSub.targetProductId, mappedSub.targetVariationId)}
                          </div>
                        )}
                      </td>
                      <td className="quantity-cell">{mappedSub.targetQuantity}</td>
                      <td>
                        <div className="action-buttons">
                          <button
                            onClick={() => handleOpenModal(mappedSub)}
                            className="edit-btn"
                          >
                            ✏️ Sửa
                          </button>
                          <button
                            onClick={() => handleDelete(mappedSub.id)}
                            className="delete-btn"
                          >
                            🗑️ Xóa
                          </button>
                        </div>
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Modal */}
      {showModal && (
        <div className="substitution-modal-overlay" onClick={handleCloseModal}>
          <div className="substitution-modal" onClick={(e) => e.stopPropagation()}>
            <div className="modal-header">
              <h3>
                {editingSubstitution ? 'Sửa Thuốc Thay Thế' : 'Thêm Thuốc Thay Thế'}
              </h3>
            </div>
            
            <div className="modal-form">
              <div className="form-row">
                <div className="form-group">
                  <label>
                    Thuốc Gốc <span className="required">*</span>
                  </label>
                  <select
                    value={formData.sourceProductId}
                    onChange={(e) => {
                      setFormData({ ...formData, sourceProductId: e.target.value, sourceVariationId: '' });
                    }}
                  >
                    <option value="">-- Chọn sản phẩm --</option>
                    {products.map((p) => (
                      <option key={p.id} value={p.id}>
                        {p.code ? `${p.code} - ` : ''}{p.name}
                        {p.price !== undefined ? ` - ${formatCurrency(p.price)}` : ''}
                      </option>
                    ))}
                  </select>
                </div>
                
                <div className="form-group">
                  <label>Biến Thể Gốc</label>
                  <select
                    value={formData.sourceVariationId}
                    onChange={(e) => setFormData({ ...formData, sourceVariationId: e.target.value })}
                    disabled={!formData.sourceProductId}
                  >
                    <option value="">-- Tất cả biến thể --</option>
                    {products
                      .find(p => p.id === formData.sourceProductId)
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
                  Số Lượng Gốc <span className="required">*</span>
                </label>
                <input
                  type="number"
                  min="1"
                  value={formData.sourceQuantity}
                  onChange={(e) => setFormData({ ...formData, sourceQuantity: parseInt(e.target.value) || 1 })}
                />
              </div>
              
              <div className="equals-separator">=</div>
              
              {/* Danh sách các thuốc thay thế */}
              <div className="targets-section">
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '12px' }}>
                  <label style={{ fontWeight: '600', color: '#374151', fontSize: '14px' }}>
                    Thuốc Thay Thế <span className="required">*</span>
                  </label>
                  <button
                    type="button"
                    onClick={addTarget}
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
                    + Thêm Thuốc Thay Thế
                  </button>
                </div>
                
                {formData.targets.map((target, index) => (
                  <div key={index} style={{ 
                    border: '1px solid #e5e7eb', 
                    borderRadius: '8px', 
                    padding: '16px', 
                    marginBottom: '12px',
                    backgroundColor: '#f9fafb'
                  }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '12px' }}>
                      <span style={{ fontWeight: '600', color: '#374151' }}>Thuốc thay thế #{index + 1}</span>
                      {formData.targets.length > 1 && (
                        <button
                          type="button"
                          onClick={() => removeTarget(index)}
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
                          Thuốc Thay Thế <span className="required">*</span>
                        </label>
                        <select
                          value={target.targetProductId}
                          onChange={(e) => updateTarget(index, 'targetProductId', e.target.value)}
                        >
                          <option value="">-- Chọn sản phẩm --</option>
                          {products.map((p) => (
                            <option key={p.id} value={p.id}>
                              {p.code ? `${p.code} - ` : ''}{p.name}
                              {p.price !== undefined ? ` - ${formatCurrency(p.price)}` : ''}
                            </option>
                          ))}
                        </select>
                      </div>
                      
                      <div className="form-group">
                        <label>Biến Thể Thay Thế</label>
                        <select
                          value={target.targetVariationId}
                          onChange={(e) => updateTarget(index, 'targetVariationId', e.target.value)}
                          disabled={!target.targetProductId}
                        >
                          <option value="">-- Tất cả biến thể --</option>
                          {products
                            .find(p => p.id === target.targetProductId)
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
                        Số Lượng Thay Thế <span className="required">*</span>
                      </label>
                      <input
                        type="number"
                        min="1"
                        value={target.targetQuantity}
                        onChange={(e) => updateTarget(index, 'targetQuantity', parseInt(e.target.value) || 1)}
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
                {editingSubstitution ? 'Cập Nhật' : 'Tạo Mới'}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};

export default ProductSubstitutionConfig;

