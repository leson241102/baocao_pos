import { useState, useEffect } from 'react';
import axios from 'axios';
import './OrderDetails.css';

interface OrderDetail {
  id: number;
  /** Mã đơn POS (orders.order_code) */
  orderCode?: string | null;
  status: number;
  statusName?: string;
  totalPrice: number;
  shippingFee: number;
  cod: number;
  moneyToCollect: number;
  insertedAt: string;
  updatedAt: string;
  timeAssignCare?: string;
  customerName?: string;
  customerPhone?: string;
  customerId?: string;
  creatorName?: string;
  creatorId?: string;
  careName?: string;
  careId?: string;
  orderSourcesName?: string;
  warehouseId?: string;
  ltReal?: number | null; // LT Real từ customers.lt_real
  products?: string; // Danh sách sản phẩm
  ltType?: string; // Loại LT: 'LT' hoặc 'LT 1/2'
}

const OrderDetails = () => {
  // Đọc URL params
  const urlParams = new URLSearchParams(window.location.search);
  const urlCreatorId = urlParams.get('creatorId');
  const urlFromDate = urlParams.get('fromDate');
  const urlToDate = urlParams.get('toDate');
  const urlZaloOnly = urlParams.get('zaloOnly') === 'true';
  const urlUseInsertedAtForDataReceived = urlParams.get('useInsertedAtForDataReceived');
  const urlCompletedOnly = urlParams.get('completedOnly') === 'true';

  const [orders, setOrders] = useState<OrderDetail[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fromDate] = useState<string>(() => {
    if (urlFromDate) return urlFromDate;
    const date = new Date();
    date.setDate(date.getDate() - 30);
    return date.toISOString().split('T')[0];
  });
  const [toDate] = useState<string>(() => {
    if (urlToDate) {
      // Nếu có toDate từ URL, sử dụng trực tiếp
      return urlToDate;
    }
    const date = new Date();
    date.setDate(date.getDate() + 1);
    return date.toISOString().split('T')[0];
  });
  const [filterCustomer, setFilterCustomer] = useState<string>(''); // Gộp tên khách và SĐT thành 1 field
  const [filterLt, setFilterLt] = useState<string>(''); // Filter theo LT frontend: 'LT' | 'LT_LE' | 'LT_1_2'
  const [filterLtReal, setFilterLtReal] = useState<string>(''); // Filter theo LT Real (người dùng nhập số)
  const [filterCreatorId] = useState<string>(urlCreatorId || '');
  const [sortColumn, setSortColumn] = useState<string>(''); // Cột để sắp xếp
  const [sortOrder, setSortOrder] = useState<'asc' | 'desc'>('desc'); // Thứ tự sắp xếp: 'asc' (tăng dần) hoặc 'desc' (giảm dần)

  useEffect(() => {
    fetchOrders();
  }, [fromDate, toDate, filterCreatorId, filterLtReal, urlZaloOnly]);
  // Note: filterCustomer không cần trong dependency vì chỉ filter ở frontend

  const fetchOrders = async () => {
    try {
      setLoading(true);
      setError(null);
      
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/order-details` : '/api/reports/order-details';
      
      // Tính toán toDate để bao gồm cả ngày cuối cùng
      // Nếu toDate là "2025-08-31", ta muốn query đến "2025-09-01 00:00:00" (exclusive)
      // Để bao gồm tất cả đơn hàng trong ngày 31/08
      const toDateObj = new Date(toDate + 'T00:00:00Z');
      toDateObj.setUTCDate(toDateObj.getUTCDate() + 1); // Thêm 1 ngày để bao gồm cả ngày cuối
      
      const urlParams = new URLSearchParams(window.location.search);
      const excludeCombo = urlParams.get('excludeCombo') === 'true'; // Đọc từ URL params
      
      const params: any = {
        fromDate: fromDate + 'T00:00:00Z',
        toDate: toDateObj.toISOString() // Format: 2025-09-01T00:00:00Z (exclusive)
      };
      
      if (filterCreatorId) {
        params.creatorId = filterCreatorId;
      }
      
      if (excludeCombo) {
        params.excludeCombo = true; // Truyền parameter để backend filter
      }
      if (urlZaloOnly) {
        params.zaloOnly = true;
      }
      if (urlUseInsertedAtForDataReceived !== null) {
        params.useInsertedAtForDataReceived = urlUseInsertedAtForDataReceived === 'true';
      }
      if (urlCompletedOnly) {
        params.completedOnly = true;
      }
      // Filter theo Tên khách / SĐT / Mã đơn chỉ lọc ở FRONTEND, không gửi lên backend
      if (filterLtReal) {
        params.filterLtReal = filterLtReal; // Gửi string: '1', '2', '3', '4', '>4'
      }
      
      const response = await axios.get(url, { 
        params,
        timeout: 60000 // 60 seconds timeout
      });

      // Backend đang trả về field PascalCase (Id, CustomerName, CustomerPhone, Products, ...)
      // nên cần normalize về camelCase để frontend dùng thống nhất
      const rawOrders = response.data?.orders ?? response.data ?? [];
      
      if (!Array.isArray(rawOrders)) {
        console.error('Invalid response format:', response.data);
        setError('Định dạng dữ liệu không hợp lệ');
        setOrders([]);
        return;
      }

      const normalized: OrderDetail[] = (Array.isArray(rawOrders) ? rawOrders : []).map((o: any) => ({
        id: o.id ?? o.Id ?? 0,
        orderCode: o.orderCode ?? o.OrderCode ?? null,
        status: o.status ?? o.Status ?? 0,
        statusName: o.statusName ?? o.StatusName,
        totalPrice: o.totalPrice ?? o.TotalPrice ?? 0,
        shippingFee: o.shippingFee ?? o.ShippingFee ?? 0,
        cod: o.cod ?? o.Cod ?? 0,
        moneyToCollect: o.moneyToCollect ?? o.MoneyToCollect ?? 0,
        insertedAt: o.insertedAt ?? o.InsertedAt ?? '',
        updatedAt: o.updatedAt ?? o.UpdatedAt ?? '',
        timeAssignCare: o.timeAssignCare ?? o.TimeAssignCare,
        customerName: o.customerName ?? o.CustomerName,
        customerPhone: o.customerPhone ?? o.CustomerPhone,
        customerId: o.customerId ?? o.CustomerId,
        creatorName: o.creatorName ?? o.CreatorName,
        creatorId: o.creatorId ?? o.CreatorId,
        careName: o.careName ?? o.CareName,
        careId: o.careId ?? o.CareId,
        orderSourcesName: o.orderSourcesName ?? o.OrderSourcesName,
        warehouseId: o.warehouseId ?? o.WarehouseId,
        ltReal: o.ltReal ?? o.LtReal ?? null,
        products: o.products ?? o.Products,
        ltType: o.ltType ?? o.LtType
      }));

      setOrders(normalized);
    } catch (err: any) {
      console.error('Error fetching order details:', err);
      const errorMessage = err.response?.data?.error 
        || err.response?.data?.message 
        || err.message 
        || 'Không thể tải danh sách đơn hàng';
      setError(errorMessage);
      setOrders([]);
    } finally {
      setLoading(false);
    }
  };

  const formatDateTime = (dateString: string) => {
    try {
      const date = new Date(dateString);
      return date.toLocaleString('vi-VN', {
        year: 'numeric',
        month: '2-digit',
        day: '2-digit',
        hour: '2-digit',
        minute: '2-digit',
        second: '2-digit'
      });
    } catch {
      return dateString;
    }
  };

  const formatCurrency = (value: number) => {
    return new Intl.NumberFormat('vi-VN').format(value);
  };

  const filteredOrders = orders.filter(order => {
    // Filter theo tên khách, SĐT hoặc mã đơn (gộp thành 1 field)
    if (filterCustomer) {
      const searchTerm = filterCustomer.toLowerCase();
      const matchesName = order.customerName && order.customerName.toLowerCase().includes(searchTerm);
      const matchesPhone = order.customerPhone && order.customerPhone.includes(filterCustomer);
      const matchesOrderId = String(order.id).includes(filterCustomer);
      const oc = order.orderCode ? String(order.orderCode).toLowerCase() : '';
      const matchesOrderCode = oc.length > 0 && oc.includes(searchTerm);
      if (!matchesName && !matchesPhone && !matchesOrderId && !matchesOrderCode) {
        return false;
      }
    }

    // Filter theo LT chỉ ở frontend để phản hồi nhanh.
    if (filterLt) {
      const ltRaw = (order.ltType || '').trim().toUpperCase();
      const ltNorm =
        ltRaw === 'FULL' || ltRaw === 'LT' ? 'LT' :
        ltRaw === 'ODD' || ltRaw.includes('LẺ') || ltRaw.includes('LE') ? 'LT_LE' :
        ltRaw === 'HALF' || ltRaw.includes('1/2') ? 'LT_1_2' :
        '';
      if (ltNorm !== filterLt) {
        return false;
      }
    }

    return true;
  });

  // Hàm lấy tên cột để hiển thị
  const getSortColumnName = (column: string): string => {
    const columnNames: { [key: string]: string } = {
      'id': 'Mã đơn (order_code / ID)',
      'customerName': 'Tên khách',
      'customerPhone': 'SĐT',
      'creatorName': 'Người tạo',
      'ltType': 'LT',
      'totalPrice': 'Tổng tiền',
      'cod': 'COD',
      'insertedAt': 'Thời gian tạo',
      'ltReal': 'LT Real',
      'products': 'Sản phẩm',
      'orderSourcesName': 'Nguồn'
    };
    return columnNames[column] || column;
  };

  // Sắp xếp orders
  const sortedOrders = [...filteredOrders].sort((a, b) => {
    if (!sortColumn) return 0;

    let aValue: any;
    let bValue: any;

    switch (sortColumn) {
      case 'id':
        aValue = a.id;
        bValue = b.id;
        break;
      case 'customerName':
        aValue = (a.customerName || '').toLowerCase();
        bValue = (b.customerName || '').toLowerCase();
        break;
      case 'customerPhone':
        aValue = a.customerPhone || '';
        bValue = b.customerPhone || '';
        break;
      case 'creatorName':
        aValue = (a.creatorName || '').toLowerCase();
        bValue = (b.creatorName || '').toLowerCase();
        break;
      case 'ltType':
        aValue = (a.ltType || '').toLowerCase();
        bValue = (b.ltType || '').toLowerCase();
        break;
      case 'totalPrice':
        aValue = a.totalPrice || 0;
        bValue = b.totalPrice || 0;
        break;
      case 'cod':
        aValue = a.cod || 0;
        bValue = b.cod || 0;
        break;
      case 'insertedAt':
        aValue = a.insertedAt ? new Date(a.insertedAt).getTime() : 0;
        bValue = b.insertedAt ? new Date(b.insertedAt).getTime() : 0;
        break;
      case 'ltReal':
        aValue = a.ltReal !== null && a.ltReal !== undefined ? a.ltReal : -1;
        bValue = b.ltReal !== null && b.ltReal !== undefined ? b.ltReal : -1;
        break;
      case 'products':
        aValue = (a.products || '').toLowerCase();
        bValue = (b.products || '').toLowerCase();
        break;
      case 'orderSourcesName':
        aValue = (a.orderSourcesName || '').toLowerCase();
        bValue = (b.orderSourcesName || '').toLowerCase();
        break;
      default:
        return 0;
    }

    // So sánh
    if (aValue < bValue) {
      return sortOrder === 'asc' ? -1 : 1;
    }
    if (aValue > bValue) {
      return sortOrder === 'asc' ? 1 : -1;
    }
    return 0;
  });

  return (
    <div className="order-details-container">
      <div className="order-details-header">
        <h1>📦 Chi Tiết Đơn Hàng</h1>
        <p>Xem thông tin chi tiết đơn hàng: khách hàng, người tạo</p>
      </div>

      <div className="order-details-controls">
        <div className="control-group">
          <button onClick={fetchOrders} className="refresh-btn" disabled={loading}>
            {loading ? '⏳ Đang tải...' : '🔄 Tải lại'}
          </button>
        </div>

        <div className="filter-group">
          <label>
            Lọc theo Tên khách / SĐT / Mã đơn:
            <input
              type="text"
              value={filterCustomer}
              onChange={(e) => setFilterCustomer(e.target.value)}
              placeholder="Tên khách hàng, số điện thoại hoặc mã đơn..."
              className="filter-input"
            />
          </label>
          <label>
            Lọc theo LT:
            <select
              value={filterLt}
              onChange={(e) => setFilterLt(e.target.value)}
              className="filter-select"
            >
              <option value="">Tất cả</option>
              <option value="LT">LT</option>
              <option value="LT_LE">LT Lẻ</option>
              <option value="LT_1_2">LT 1/2</option>
            </select>
          </label>
          <label>
            Lọc theo LT Real:
            <select
              value={filterLtReal}
              onChange={(e) => setFilterLtReal(e.target.value)}
              className="filter-select"
            >
              <option value="">Tất cả</option>
              <option value="1">1</option>
              <option value="2">2</option>
              <option value="3">3</option>
              <option value="4">4</option>
              <option value=">4">&gt;4</option>
            </select>
          </label>
          {(filterCustomer || filterLt || filterLtReal) && (
            <button
              onClick={() => {
                setFilterCustomer('');
                setFilterLt('');
                setFilterLtReal('');
              }}
              className="clear-filter-btn"
            >
              ✖️ Xóa bộ lọc
            </button>
          )}
        </div>

        <div className="sort-group" style={{ marginTop: '15px', padding: '10px', backgroundColor: '#f5f5f5', borderRadius: '5px' }}>
          <label style={{ marginRight: '15px' }}>
            Sắp xếp theo:
            <select
              value={sortColumn}
              onChange={(e) => setSortColumn(e.target.value)}
              className="filter-select"
              style={{ marginLeft: '5px' }}
            >
              <option value="">Không sắp xếp</option>
              <option value="id">Mã đơn (ID)</option>
              <option value="customerName">Tên khách</option>
              <option value="customerPhone">SĐT</option>
              <option value="creatorName">Người tạo</option>
              <option value="ltType">LT</option>
              <option value="totalPrice">Tổng tiền</option>
              <option value="cod">COD</option>
              <option value="insertedAt">Thời gian tạo</option>
              <option value="ltReal">LT Real</option>
              <option value="products">Sản phẩm</option>
              <option value="orderSourcesName">Nguồn</option>
            </select>
          </label>
          {sortColumn && (
            <label>
              Thứ tự:
              <select
                value={sortOrder}
                onChange={(e) => setSortOrder(e.target.value as 'asc' | 'desc')}
                className="filter-select"
                style={{ marginLeft: '5px' }}
              >
                <option value="asc">Tăng dần (A-Z, nhỏ → lớn)</option>
                <option value="desc">Giảm dần (Z-A, lớn → nhỏ)</option>
              </select>
            </label>
          )}
        </div>
      </div>

      {error && (
        <div className="error-message">
          ❌ {error}
        </div>
      )}

      {loading ? (
        <div className="loading-container">
          <div className="spinner"></div>
          <p>Đang tải dữ liệu...</p>
        </div>
      ) : (
        <div className="table-wrapper">
          <div className="table-info">
            <span>Tổng số đơn: <strong>{sortedOrders.length}</strong> / {orders.length}</span>
            {sortColumn && (
              <span style={{ marginLeft: '20px', color: '#666', fontSize: '14px' }}>
                Đang sắp xếp theo: <strong>{getSortColumnName(sortColumn)}</strong> ({sortOrder === 'asc' ? 'Tăng dần' : 'Giảm dần'})
              </span>
            )}
          </div>
          <div className="table-scroll-container">
            <table className="order-details-table">
              <thead>
                <tr>
                  <th>Mã đơn (order_code)</th>
                  <th>Tên khách</th>
                  <th>SĐT</th>
                  <th>Người tạo</th>
                  <th>LT</th>
                  <th>Tổng tiền</th>
                  <th>COD</th>
                  <th>Thời gian tạo</th>
                  <th>LT Real</th>
                  <th>Sản phẩm</th>
                  <th>Nguồn</th>
                </tr>
              </thead>
              <tbody>
                {sortedOrders.length === 0 ? (
                  <tr>
                    <td colSpan={11} className="empty-data">
                      {orders.length === 0 ? 'Không có đơn hàng nào' : 'Không có đơn hàng nào khớp với bộ lọc'}
                    </td>
                  </tr>
                ) : (
                  sortedOrders.map((order) => (
                    <tr key={order.id}>
                      <td className="id-cell" title={`ID: ${order.id}`}>
                        {order.orderCode != null && order.orderCode !== '' ? order.orderCode : order.id}
                      </td>
                      <td className="name-cell">{order.customerName || '-'}</td>
                      <td className="phone-cell">{order.customerPhone || '-'}</td>
                      <td className="creator-cell">{order.creatorName || '-'}</td>
                      <td className="lt-cell">{order.ltType || '-'}</td>
                      <td className="price-cell">{formatCurrency(order.totalPrice)}</td>
                      <td className="price-cell">{formatCurrency(order.cod)}</td>
                      <td className="time-cell">{formatDateTime(order.insertedAt)}</td>
                      <td className="data-cell">{order.ltReal !== null && order.ltReal !== undefined ? order.ltReal : '-'}</td>
                      <td className="name-cell" style={{ maxWidth: '300px', wordBreak: 'break-word', whiteSpace: 'pre-line' }} title={order.products || ''}>
                        {order.products || '-'}
                      </td>
                      <td className="source-cell">{order.orderSourcesName || '-'}</td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
};

export default OrderDetails;

