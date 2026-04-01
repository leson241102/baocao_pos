import { useState, useEffect } from 'react';
import axios from 'axios';
import './PerformanceReport.css';

const ComboConfig = () => {
  const [showLtConfigModal, setShowLtConfigModal] = useState(false);
  const [editingComboId, setEditingComboId] = useState<number | null>(null);
  const [products, setProducts] = useState<any[]>([]);
  const [loadingProducts, setLoadingProducts] = useState(false);
  const [hasCombosInDb, setHasCombosInDb] = useState<boolean>(true); // Track xem có combo trong DB không
  
  // Chế độ: 'LT' hoặc 'LT_1_2'
  const [comboType, setComboType] = useState<'LT' | 'LT_1_2'>('LT');
  
  // Cấu hình LT - có thể tùy chỉnh
  const [ltConfig, setLtConfig] = useState(() => {
    const saved = localStorage.getItem('ltConfig');
    if (saved) {
      try {
        return JSON.parse(saved);
      } catch {
        // Nếu parse lỗi, dùng mặc định
      }
    }
    return {
      combos: [
        {
          id: 1,
          name: 'Combo 1',
          products: [
            { productId: '', variationId: '', minQuantity: 1 }
          ]
        }
      ]
    };
  });

  // Load dữ liệu khi component mount hoặc comboType thay đổi
  useEffect(() => {
    fetchCombosFromDatabase();
    fetchProducts();
  }, [comboType]);

  // Load combos from database
  const fetchCombosFromDatabase = async () => {
    try {
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/combos` : '/api/reports/combos';
      console.log('Loading combos from:', url, 'comboType:', comboType);
      // Đảm bảo gửi comboType đúng cách
      const params = comboType ? { comboType: comboType } : {};
      console.log('Request params:', params);
      const response = await axios.get(url, {
        params: params
      });
      console.log('Combos response:', response.data);
      
      let combosList: any[] = [];
      if (response.data && Array.isArray(response.data.combos)) {
        combosList = response.data.combos;
      } else if (response.data && Array.isArray(response.data.Combos)) {
        combosList = response.data.Combos;
      } else if (Array.isArray(response.data)) {
        combosList = response.data;
      }
      
      if (combosList && combosList.length > 0) {
        // Convert database format to frontend format - giống code cũ trong PerformanceReport
        const combos = combosList.map((dbCombo: any, index: number) => ({
          id: dbCombo.id || dbCombo.Id || Date.now() + index,
          name: dbCombo.name || dbCombo.Name || `Combo ${index + 1}`,
          products: (dbCombo.products || dbCombo.Products || []).map((p: any) => ({
            productId: p.productId || p.ProductId || '',
            variationId: p.variationId || p.VariationId || '',
            minQuantity: p.quantity || p.Quantity || 1
          }))
        }));
        
        const newConfig = {
          combos: combos
        };
        
        setLtConfig(newConfig);
        localStorage.setItem('ltConfig', JSON.stringify(newConfig));
        setHasCombosInDb(true); // Có combo trong DB
        console.log('✅ Đã load combo từ database:', combos.length);
      } else {
        // Không có combo trong DB
        setHasCombosInDb(false);
        // Nếu không có combo trong DB, load từ localStorage
        const saved = localStorage.getItem('ltConfig');
        if (saved) {
          try {
            const parsed = JSON.parse(saved);
            if (parsed.combos && parsed.combos.length > 0) {
              setLtConfig(parsed);
            } else {
              // Không có trong localStorage, set empty
              setLtConfig({ combos: [] });
            }
          } catch (e) {
            console.error('Error parsing saved config:', e);
            setLtConfig({ combos: [] });
          }
        } else {
          // Không có trong localStorage, set empty
          setLtConfig({ combos: [] });
        }
      }
    } catch (error: any) {
      console.error('❌ Lỗi khi load combo từ database:', error);
      // Nếu lỗi, coi như không có combo trong DB
      setHasCombosInDb(false);
      // Nếu lỗi, load từ localStorage
      const saved = localStorage.getItem('ltConfig');
      if (saved) {
        try {
          const parsed = JSON.parse(saved);
          if (parsed.combos && parsed.combos.length > 0) {
            setLtConfig(parsed);
          } else {
            setLtConfig({ combos: [] });
          }
        } catch (e) {
          console.error('Error parsing saved config:', e);
          setLtConfig({ combos: [] });
        }
      } else {
        setLtConfig({ combos: [] });
      }
    }
  };

  const fetchProducts = async () => {
    try {
      setLoadingProducts(true);
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/products` : '/api/reports/products';
      console.log('Fetching products from:', url);
      const response = await axios.get(url);
      console.log('Products response:', response.data);
      console.log('Products response keys:', Object.keys(response.data || {}));
      
      let productsList: any[] = [];
      if (response.data && Array.isArray(response.data.products)) {
        productsList = response.data.products;
        console.log('Found products (lowercase), length:', productsList.length);
      } else if (response.data && Array.isArray(response.data.Products)) {
        productsList = response.data.Products;
        console.log('Found Products (uppercase), length:', productsList.length);
      } else if (Array.isArray(response.data)) {
        productsList = response.data;
        console.log('Response is array, length:', productsList.length);
      } else {
        console.warn('No products found in response:', response.data);
      }
      
      console.log('Setting products, count:', productsList.length);
      if (productsList.length > 0) {
        console.log('First product sample:', productsList[0]);
      }
      setProducts(productsList);
    } catch (error: any) {
      console.error('❌ Error fetching products:', error);
      console.error('Error response:', error.response?.data);
    } finally {
      setLoadingProducts(false);
    }
  };

  const formatCurrency = (value: number): string => {
    return new Intl.NumberFormat('vi-VN').format(value);
  };

  const handleAddCombo = () => {
    const newCombo = {
      id: Date.now(),
      name: `Combo ${ltConfig.combos.length + 1}`,
      products: [
        { productId: '', variationId: '', minQuantity: 1 }
      ]
    };
    const newConfig = {
      ...ltConfig,
      combos: [...ltConfig.combos, newCombo]
    };
    setLtConfig(newConfig);
    localStorage.setItem('ltConfig', JSON.stringify(newConfig));
    setEditingComboId(newCombo.id);
  };

  const handleDeleteComboFromDatabase = async (comboId: number, comboName: string) => {
    if (!window.confirm(`Bạn có chắc muốn xóa combo "${comboName || `Combo ${comboId}`}"?\n\nHành động này sẽ xóa combo khỏi database và được ghi log với action "XOA_COMBO".`)) {
      return;
    }
    try {
      // Luôn dùng relative path để proxy hoạt động đúng
      // Build URL với query params để đảm bảo comboType được gửi đúng
      const queryParams = new URLSearchParams();
      if (comboName) queryParams.append('comboName', comboName);
      if (comboType) queryParams.append('comboType', comboType); // Thêm comboType vào params
      const url = `/api/reports/combos/${comboId}${queryParams.toString() ? '?' + queryParams.toString() : ''}`;
      console.log('🗑️ [DeleteCombo] Deleting combo:', { url, comboId, comboName, comboType, queryString: queryParams.toString() });
      
      const response = await axios.delete(url);
      
      if (response.status >= 200 && response.status < 300 && (response.data?.Success || response.data?.success || true)) {
        console.log('✅ Đã xóa combo từ database:', response.data?.Message || 'Thành công');
        alert('✅ Đã xóa combo thành công! Log đã được ghi vào database với action "XOA_COMBO".');
        await fetchCombosFromDatabase();
      } else {
        alert('❌ Lỗi khi xóa combo: ' + (response.data?.Message || response.data?.Error || 'Unknown error'));
      }
    } catch (error: any) {
      console.error('❌ Lỗi khi xóa combo từ database:', error);
      if (error.response) {
        const errorMsg = error.response.data?.Message || error.response.data?.Error || error.message;
        alert('❌ Lỗi khi xóa combo: ' + errorMsg);
      } else {
        alert('❌ Lỗi khi xóa combo: ' + error.message);
      }
    }
  };

  const handleSaveLtConfig = async () => {
    try {
      localStorage.setItem('ltConfig', JSON.stringify(ltConfig));
      
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/save-combos` : '/api/reports/save-combos';
      
      console.log('Combos data:', JSON.stringify(ltConfig.combos, null, 2));
      console.log('Combos count:', ltConfig.combos?.length || 0);
      
      const response = await axios.post(url, {
        combos: ltConfig.combos,
        comboType: comboType
      }, {
        headers: {
          'Content-Type': 'application/json'
        }
      });
      
      if (response.data.Success) {
        console.log('✅ Đã lưu combo vào database:', response.data.Message);
        alert('✅ Đã lưu cấu hình LT thành công!');
        setHasCombosInDb(true); // Đã có combo trong DB sau khi lưu
      } else {
        console.log('✅ Đã lưu combo vào database:', response.data);
        alert('✅ Đã lưu cấu hình LT thành công!');
        setHasCombosInDb(true); // Đã có combo trong DB sau khi lưu
      }
      
      setShowLtConfigModal(false);
      await fetchCombosFromDatabase();
    } catch (error: any) {
      console.error('❌ Lỗi khi lưu combo vào database:', error);
      // Vẫn lưu vào localStorage nếu lỗi database
      alert('Lỗi khi lưu vào database. Đã lưu vào localStorage. Vui lòng thử lại sau.');
    }
  };

  const handleResetLtConfig = () => {
    const defaultConfig = {
      combos: [
        {
          id: 1,
          name: 'Combo 1',
          products: [
            { productId: '', variationId: '', minQuantity: 1 }
          ]
        }
      ]
    };
    setLtConfig(defaultConfig);
    localStorage.setItem('ltConfig', JSON.stringify(defaultConfig));
  };

  const handleUpdateCombo = (comboId: number, field: string, value: any) => {
    const newConfig = {
      ...ltConfig,
      combos: ltConfig.combos.map((c: any) =>
        c.id === comboId ? { ...c, [field]: value } : c
      )
    };
    setLtConfig(newConfig);
    localStorage.setItem('ltConfig', JSON.stringify(newConfig));
  };

  const handleAddProductToCombo = (comboId: number) => {
    const newConfig = {
      ...ltConfig,
      combos: ltConfig.combos.map((c: any) =>
        c.id === comboId
          ? {
              ...c,
              products: [...(c.products || []), { productId: '', variationId: '', minQuantity: 1 }]
            }
          : c
      )
    };
    setLtConfig(newConfig);
    localStorage.setItem('ltConfig', JSON.stringify(newConfig));
  };

  const handleRemoveProductFromCombo = (comboId: number, productIndex: number) => {
    const newConfig = {
      ...ltConfig,
      combos: ltConfig.combos.map((c: any) =>
        c.id === comboId
          ? {
              ...c,
              products: c.products.filter((_: any, idx: number) => idx !== productIndex)
            }
          : c
      )
    };
    setLtConfig(newConfig);
    localStorage.setItem('ltConfig', JSON.stringify(newConfig));
  };

  const handleUpdateProductInCombo = (comboId: number, productIndex: number, updates: { [key: string]: any }) => {
    console.log('handleUpdateProductInCombo:', { comboId, productIndex, updates });
    
    const combo = ltConfig.combos.find((c: any) => c.id === comboId);
    if (!combo) {
      console.error('Combo not found with id:', comboId);
      return;
    }
    
    if (!combo.products || productIndex >= combo.products.length) {
      console.error('Product index out of range:', { productIndex, productsLength: combo.products?.length });
      return;
    }
    
    const newConfig = {
      ...ltConfig,
      combos: ltConfig.combos.map((c: any) => {
        if (c.id === comboId) {
          const updatedProducts = (c.products || []).map((p: any, idx: number) => {
            if (idx === productIndex) {
              const updated = { ...p, ...updates };
              console.log('Updating product:', { old: p, new: updated });
              return updated;
            }
            return p;
          });
          return {
            ...c,
            products: updatedProducts
          };
        }
        return c;
      })
    };
    
    console.log('New config after update:', newConfig);
    setLtConfig(newConfig);
    localStorage.setItem('ltConfig', JSON.stringify(newConfig));
  };

  return (
    <div className="performance-report-container">
      {/* Tab chọn loại combo */}
      <div style={{ display: 'flex', gap: '10px', padding: '16px 20px', borderBottom: '2px solid #e5e7eb', background: '#f9fafb' }}>
        <button
          onClick={() => setComboType('LT')}
          style={{
            padding: '10px 20px',
            background: comboType === 'LT' ? 'linear-gradient(135deg, #667eea 0%, #764ba2 100%)' : '#e5e7eb',
            color: comboType === 'LT' ? 'white' : '#666',
            border: 'none',
            borderRadius: '6px',
            cursor: 'pointer',
            fontSize: '14px',
            fontWeight: 600,
            transition: 'all 0.2s'
          }}
        >
          ⚙️ Cấu hình LT
        </button>
        <button
          onClick={() => setComboType('LT_1_2')}
          style={{
            padding: '10px 20px',
            background: comboType === 'LT_1_2' ? 'linear-gradient(135deg, #667eea 0%, #764ba2 100%)' : '#e5e7eb',
            color: comboType === 'LT_1_2' ? 'white' : '#666',
            border: 'none',
            borderRadius: '6px',
            cursor: 'pointer',
            fontSize: '14px',
            fontWeight: 600,
            transition: 'all 0.2s'
          }}
        >
          ⚙️ Cấu hình LT 1/2
        </button>
      </div>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', padding: '16px 20px', borderBottom: '2px solid #e5e7eb', background: '#f9fafb' }}>
        <h2 style={{ margin: 0, fontSize: '18px', fontWeight: 600, color: '#111827' }}>
          ⚙️ {comboType === 'LT' ? 'Cấu Hình LT' : 'Cấu Hình LT 1/2'} - Tổng số combo: {ltConfig.combos?.length || 0}
        </h2>
        <button
          className="btn-add-combo"
          onClick={() => {
            handleAddCombo();
            setShowLtConfigModal(true);
          }}
          style={{ 
            padding: '8px 16px',
            background: 'linear-gradient(135deg, #667eea 0%, #764ba2 100%)',
            color: 'white',
            border: 'none',
            borderRadius: '6px',
            cursor: 'pointer',
            fontSize: '14px',
            fontWeight: 600,
            transition: 'all 0.2s'
          }}
        >
          + Thêm combo
        </button>
      </div>
      <div className="table-scroll-container">
        <table className="performance-table">
          <thead>
            <tr className="header-row">
              <th style={{ minWidth: '50px', width: '50px' }}>STT</th>
              <th style={{ minWidth: '200px' }}>Tên Combo</th>
              <th style={{ minWidth: '250px' }}>Sản phẩm</th>
              <th style={{ minWidth: '150px' }}>Giá (đơn vị)</th>
              <th style={{ minWidth: '100px' }}>Số lượng</th>
              <th style={{ minWidth: '150px' }}>Thành tiền</th>
              <th style={{ minWidth: '150px' }}>Giá Combo</th>
              <th style={{ minWidth: '150px' }}>Thao tác</th>
            </tr>
          </thead>
          <tbody>
            {!ltConfig.combos || ltConfig.combos.length === 0 ? (
              <tr>
                <td colSpan={8} className="empty-data" style={{ textAlign: 'center', padding: '40px', fontSize: '16px', color: '#666' }}>
                  {!hasCombosInDb ? (
                    <div>
                      <p style={{ margin: 0, fontSize: '18px', fontWeight: 600, color: '#374151', marginBottom: '8px' }}>
                        Chưa có combo nào được cấu hình
                      </p>
                      <p style={{ margin: 0, fontSize: '14px', color: '#6b7280' }}>
                        Vui lòng nhấn nút "+ Thêm combo" để tạo combo mới
                      </p>
                    </div>
                  ) : (
                    <div>
                      <p style={{ margin: 0, fontSize: '18px', fontWeight: 600, color: '#374151', marginBottom: '8px' }}>
                        Chưa có combo nào
                      </p>
                      <p style={{ margin: 0, fontSize: '14px', color: '#6b7280' }}>
                        Vui lòng thêm combo mới
                      </p>
                    </div>
                  )}
                </td>
              </tr>
            ) : (
              ltConfig.combos.flatMap((combo: any, comboIndex: number) => {
                const comboRows: JSX.Element[] = [];
                const productsInCombo = combo.products || [];
                
                let comboTotalPrice = 0;
                productsInCombo.forEach((product: any) => {
                  const selectedProduct = products.find((p: any) => (p.Id || p.id) === product.productId);
                  const selectedVariation = selectedProduct?.Variations?.find((v: any) => (v.Id || v.id) === product.variationId);
                  
                  const unitPrice = selectedVariation 
                    ? (selectedVariation.Price || selectedVariation.price || 0)
                    : (selectedProduct ? (selectedProduct.Price || selectedProduct.price || 0) : 0);
                  const quantity = product.minQuantity || 0;
                  const totalPrice = unitPrice * quantity;
                  comboTotalPrice += totalPrice;
                });
                
                productsInCombo.forEach((product: any, productIndex: number) => {
                  const selectedProduct = products.find((p: any) => (p.Id || p.id) === product.productId);
                  const selectedVariation = selectedProduct?.Variations?.find((v: any) => (v.Id || v.id) === product.variationId);
                  
                  const unitPrice = selectedVariation 
                    ? (selectedVariation.Price || selectedVariation.price || 0)
                    : (selectedProduct ? (selectedProduct.Price || selectedProduct.price || 0) : 0);
                  const quantity = product.minQuantity || 0;
                  const totalPrice = unitPrice * quantity;
                  
                  const productName = selectedVariation
                    ? `${selectedProduct?.Name || selectedProduct?.name || 'N/A'} - ${selectedVariation.Name || selectedVariation.name || 'N/A'}`
                    : (selectedProduct ? (selectedProduct.Name || selectedProduct.name || 'N/A') : 'Chưa chọn sản phẩm');
                  
                  comboRows.push(
                    <tr key={`combo-${combo.id}-product-${productIndex}`} className="data-row">
                      {productIndex === 0 && (
                        <>
                          <td rowSpan={productsInCombo.length || 1} className="data-cell" style={{ textAlign: 'center', verticalAlign: 'middle' }}>
                            {comboIndex + 1}
                          </td>
                          <td rowSpan={productsInCombo.length || 1} className="name-cell" style={{ fontWeight: 600 }}>
                            {combo.name || `Combo ${comboIndex + 1}`}
                          </td>
                        </>
                      )}
                      <td className="name-cell">{productName}</td>
                      <td className="data-cell" style={{ textAlign: 'right' }}>
                        {unitPrice > 0 ? formatCurrency(unitPrice) : '-'}
                      </td>
                      <td className="data-cell" style={{ textAlign: 'center' }}>
                        {quantity}
                      </td>
                      <td className="revenue-cell" style={{ textAlign: 'right' }}>
                        {totalPrice > 0 ? formatCurrency(totalPrice) : '-'}
                      </td>
                      {productIndex === 0 && (
                        <>
                          <td rowSpan={productsInCombo.length || 1} className="revenue-cell" style={{ textAlign: 'right', verticalAlign: 'middle', fontWeight: 600 }}>
                            {comboTotalPrice > 0 ? formatCurrency(comboTotalPrice) : '-'}
                          </td>
                          <td rowSpan={productsInCombo.length || 1} className="data-cell" style={{ textAlign: 'center', verticalAlign: 'middle' }}>
                            <div style={{ display: 'flex', gap: '8px', justifyContent: 'center', alignItems: 'center' }}>
                              <button
                                onClick={() => {
                                  setEditingComboId(combo.id);
                                  setShowLtConfigModal(true);
                                }}
                                style={{
                                  padding: '6px 10px',
                                  background: '#3b82f6',
                                  color: 'white',
                                  border: 'none',
                                  borderRadius: '4px',
                                  cursor: 'pointer',
                                  fontSize: '16px',
                                  display: 'flex',
                                  alignItems: 'center',
                                  justifyContent: 'center',
                                  width: '32px',
                                  height: '32px'
                                }}
                                title="Chỉnh sửa combo"
                              >
                                ✏️
                              </button>
                              <button
                                onClick={() => handleDeleteComboFromDatabase(combo.id, combo.name)}
                                style={{
                                  padding: '6px 10px',
                                  background: '#ef4444',
                                  color: 'white',
                                  border: 'none',
                                  borderRadius: '4px',
                                  cursor: 'pointer',
                                  fontSize: '16px',
                                  display: 'flex',
                                  alignItems: 'center',
                                  justifyContent: 'center',
                                  width: '32px',
                                  height: '32px'
                                }}
                                title="Xóa combo"
                              >
                                🗑️
                              </button>
                            </div>
                          </td>
                        </>
                      )}
                    </tr>
                  );
                });
                
                if (productsInCombo.length === 0) {
                  comboRows.push(
                    <tr key={`combo-${combo.id}-empty`} className="data-row">
                      <td className="data-cell" style={{ textAlign: 'center' }}>
                        {comboIndex + 1}
                      </td>
                      <td className="name-cell" style={{ fontWeight: 600 }}>
                        {combo.name || `Combo ${comboIndex + 1}`}
                      </td>
                      <td colSpan={4} className="empty-data" style={{ textAlign: 'center' }}>
                        Chưa có sản phẩm trong combo này
                      </td>
                      <td className="revenue-cell" style={{ textAlign: 'right', fontWeight: 600 }}>
                        -
                      </td>
                      <td className="data-cell" style={{ textAlign: 'center' }}>
                        <div style={{ display: 'flex', gap: '8px', justifyContent: 'center', alignItems: 'center' }}>
                          <button
                            onClick={() => {
                              setEditingComboId(combo.id);
                              setShowLtConfigModal(true);
                            }}
                            style={{
                              padding: '6px 10px',
                              background: '#3b82f6',
                              color: 'white',
                              border: 'none',
                              borderRadius: '4px',
                              cursor: 'pointer',
                              fontSize: '16px',
                              display: 'flex',
                              alignItems: 'center',
                              justifyContent: 'center',
                              width: '32px',
                              height: '32px'
                            }}
                            title="Chỉnh sửa combo"
                          >
                            ✏️
                          </button>
                          <button
                            onClick={() => handleDeleteComboFromDatabase(combo.id, combo.name)}
                            style={{
                              padding: '6px 10px',
                              background: '#ef4444',
                              color: 'white',
                              border: 'none',
                              borderRadius: '4px',
                              cursor: 'pointer',
                              fontSize: '16px',
                              display: 'flex',
                              alignItems: 'center',
                              justifyContent: 'center',
                              width: '32px',
                              height: '32px'
                            }}
                            title="Xóa combo"
                          >
                            🗑️
                          </button>
                        </div>
                      </td>
                    </tr>
                  );
                }
                
                return comboRows;
              })
            )}
          </tbody>
        </table>
      </div>

      {/* Modal Cấu Hình LT */}
      {showLtConfigModal && (
        <div className="modal-overlay" onClick={() => setShowLtConfigModal(false)}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()}>
            <div className="modal-header">
              <h2>⚙️ {editingComboId !== null ? 'Chỉnh Sửa Combo' : 'Cấu Hình Điều Kiện Tính LT'}</h2>
              <button className="modal-close" onClick={() => setShowLtConfigModal(false)}>×</button>
            </div>
            <div className="modal-body">
              <h3>Cấu hình điều kiện tính LT (Liệu trình):</h3>
              <p style={{ marginBottom: '16px', color: '#666' }}>
                <small>Đơn hàng thỏa mãn 1 trong các combo sẽ được tính là 1 LT</small>
              </p>
              
              {(editingComboId !== null
                ? ltConfig.combos.filter((c: any) => c.id === editingComboId)
                : ltConfig.combos).map((combo: any) => (
                <div key={combo.id} style={{ marginBottom: '24px', padding: '16px', border: '1px solid #e5e7eb', borderRadius: '8px', background: '#f9fafb' }}>
                  <div style={{ marginBottom: '12px' }}>
                    <label style={{ display: 'block', marginBottom: '4px', fontWeight: 600 }}>Tên Combo:</label>
                    <input
                      type="text"
                      value={combo.name || ''}
                      onChange={(e) => handleUpdateCombo(combo.id, 'name', e.target.value)}
                      style={{ width: '100%', padding: '8px', border: '1px solid #d1d5db', borderRadius: '4px' }}
                      placeholder="Nhập tên combo"
                    />
                  </div>
                  
                  <div style={{ marginBottom: '12px' }}>
                    <label style={{ display: 'block', marginBottom: '8px', fontWeight: 600 }}>Sản phẩm trong combo:</label>
                    {(combo.products || []).map((product: any, productIndex: number) => (
                      <div key={productIndex} style={{ marginBottom: '12px', padding: '12px', background: 'white', borderRadius: '4px', border: '1px solid #e5e7eb' }}>
                        <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr auto auto auto', gap: '8px', alignItems: 'end' }}>
                          <div>
                            <label style={{ display: 'block', marginBottom: '4px', fontSize: '12px' }}>Sản phẩm:</label>
                            <select
                              value={product.productId || ''}
                              onChange={(e) => {
                                const selectedValue = e.target.value;
                                console.log('Product selected:', { comboId: combo.id, productIndex, selectedValue });
                                handleUpdateProductInCombo(combo.id, productIndex, {
                                  productId: selectedValue,
                                  variationId: '' // Reset variation khi đổi sản phẩm
                                });
                              }}
                              style={{ width: '100%', padding: '6px', border: '1px solid #d1d5db', borderRadius: '4px' }}
                            >
                              <option value="">Chọn sản phẩm</option>
                              {products.length > 0 ? (
                                products.map((p: any) => {
                                  const productId = p.Id || p.id;
                                  const productName = p.Name || p.name || 'N/A';
                                  const productPrice = p.Price || p.price || 0;
                                  // Mã sản phẩm: chỉ quan tâm custom_id (Code) từ backend
                                  const productCode = p.Code || p.code || '';
                                  return (
                                    <option key={productId} value={productId}>
                                      {productCode ? `${productCode} - ` : ''}{productName} - {formatCurrency(productPrice)}
                                    </option>
                                  );
                                })
                              ) : (
                                <option value="" disabled>Đang tải sản phẩm... ({products.length})</option>
                              )}
                            </select>
                          </div>
                          
                          {product.productId && (() => {
                            const selectedProduct = products.find((p: any) => (p.Id || p.id) === product.productId);
                            const hasVariations = selectedProduct?.Variations && Array.isArray(selectedProduct.Variations) && selectedProduct.Variations.length > 0;
                            
                            if (!hasVariations) {
                              return null; // Không hiển thị dropdown biến thể nếu sản phẩm không có biến thể
                            }
                            
                            return (
                              <div>
                                <label style={{ display: 'block', marginBottom: '4px', fontSize: '12px' }}>Biến thể:</label>
                                <select
                                  value={product.variationId || ''}
                                  onChange={(e) => handleUpdateProductInCombo(combo.id, productIndex, { variationId: e.target.value })}
                                  style={{ width: '100%', padding: '6px', border: '1px solid #d1d5db', borderRadius: '4px' }}
                                >
                                  <option value="">Chọn biến thể (tùy chọn)</option>
                                  {selectedProduct.Variations.map((v: any) => (
                                    <option key={v.Id || v.id} value={v.Id || v.id}>
                                      {(selectedProduct.Code || selectedProduct.code) ? `${selectedProduct.Code || selectedProduct.code} - ` : ''}
                                      {v.Name || v.name || 'N/A'} - {formatCurrency(v.Price || v.price || 0)}
                                    </option>
                                  ))}
                                </select>
                              </div>
                            );
                          })()}
                          
                          <div>
                            <label style={{ display: 'block', marginBottom: '4px', fontSize: '12px' }}>Số lượng:</label>
                            <input
                              type="number"
                              value={product.minQuantity || 1}
                              onChange={(e) => handleUpdateProductInCombo(combo.id, productIndex, { minQuantity: parseInt(e.target.value) || 1 })}
                              min="1"
                              style={{ width: '80px', padding: '6px', border: '1px solid #d1d5db', borderRadius: '4px' }}
                            />
                          </div>
                          
                          {(() => {
                            const selectedProduct = products.find((p: any) => (p.Id || p.id) === product.productId);
                            const selectedVariation = selectedProduct?.Variations?.find((v: any) => (v.Id || v.id) === product.variationId);
                            const unitPrice = selectedVariation 
                              ? (selectedVariation.Price || selectedVariation.price || 0)
                              : (selectedProduct ? (selectedProduct.Price || selectedProduct.price || 0) : 0);
                            const quantity = product.minQuantity || 1;
                            const totalPrice = unitPrice * quantity;
                            
                            if (selectedProduct && unitPrice > 0 && quantity > 0) {
                              return (
                                <div style={{ display: 'flex', alignItems: 'center', gap: '4px', fontSize: '12px', color: '#059669', fontWeight: 600 }}>
                                  <span>= {formatCurrency(totalPrice)}</span>
                                </div>
                              );
                            }
                            return null;
                          })()}
                          
                          <button
                            onClick={() => handleRemoveProductFromCombo(combo.id, productIndex)}
                            style={{
                              padding: '6px 12px',
                              background: '#ef4444',
                              color: 'white',
                              border: 'none',
                              borderRadius: '4px',
                              cursor: 'pointer',
                              fontSize: '12px'
                            }}
                          >
                            Xóa
                          </button>
                        </div>
                      </div>
                    ))}
                    
                    <button
                      onClick={() => handleAddProductToCombo(combo.id)}
                      style={{
                        padding: '8px 16px',
                        background: '#10b981',
                        color: 'white',
                        border: 'none',
                        borderRadius: '4px',
                        cursor: 'pointer',
                        fontSize: '14px'
                      }}
                    >
                      + Thêm sản phẩm
                    </button>
                  </div>
                </div>
              ))}
            </div>
            <div className="modal-footer">
              <button className="modal-btn-reset" onClick={handleResetLtConfig}>
                Reset về mặc định
              </button>
              <div>
                <button className="modal-btn-cancel" onClick={() => setShowLtConfigModal(false)}>
                  Hủy
                </button>
                <button className="modal-btn-save" onClick={handleSaveLtConfig}>
                  Lưu
                </button>
              </div>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};

export default ComboConfig;

