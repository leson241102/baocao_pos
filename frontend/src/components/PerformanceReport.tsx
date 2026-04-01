import { useState, useEffect } from 'react';
import axios from 'axios';
import * as XLSX from 'xlsx';
import './PerformanceReport.css';

interface PerformanceData {
  stt: number;
  userId: string;
  fullName: string;
  totalDataReceived: number;
  totalOrdersReceived: number; // ĐƠN HÀNG cho DOANH SỐ: đơn status = 3 trong cùng nguồn dữ liệu của kỳ lọc
  completedOrders: number;
  cancelledOrders: number; // Đơn hủy
  completionRate: number;
  lt: number;  // Liệu trình: >3 sản phẩm, không có "Cước vận chuyển", TotalAmount > 1.500.000
  ltLe: number; // LT Lẻ: đếm orders có lt_type = 'ODD' (không dùng tick)
  lt12: number; // LT 1/2: đếm orders có lt_type = 'HALF' (không dùng tick)
  lt1: number; // Liệu trình 1 (đơn thứ 2)
  lt2: number; // Liệu trình 2 (đơn thứ 3)
  lt3: number; // Liệu trình 3 (đơn thứ 4)
  lt4: number; // Liệu trình 4 (đơn thứ 5)
  dtLtLe: number;
  dtLt12: number;
  dtLt1: number;
  dtLt2: number;
  dtLt3: number;
  dtLt4: number;
  revenue: number; // Doanh thu
}

/** Chuẩn hoá 1 dòng báo cáo (API có thể trả camelCase hoặc PascalCase). */
function normalizePerformanceApiRow(item: any, idx: number): PerformanceData {
  return {
    stt: idx + 1,
    userId: String(item?.userId ?? item?.UserId ?? ''),
    fullName: item?.fullName ?? item?.FullName ?? '',
    totalDataReceived: Number(item?.totalDataReceived ?? item?.TotalDataReceived ?? 0),
    totalOrdersReceived: Number(item?.totalOrdersReceived ?? item?.TotalOrdersReceived ?? 0),
    completedOrders: Number(item?.completedOrders ?? item?.CompletedOrders ?? 0),
    cancelledOrders: Number(item?.cancelledOrders ?? item?.CancelledOrders ?? 0),
    completionRate: Number(item?.completionRate ?? item?.CompletionRate ?? 0),
    lt: Number(item?.lt ?? item?.Lt ?? 0),
    ltLe: Number(item?.ltLe ?? item?.LtLe ?? 0),
    lt12: Number(item?.lt12 ?? item?.Lt12 ?? 0),
    lt1: Number(item?.lt1 ?? item?.Lt1 ?? 0),
    lt2: Number(item?.lt2 ?? item?.Lt2 ?? 0),
    lt3: Number(item?.lt3 ?? item?.Lt3 ?? 0),
    lt4: Number(item?.lt4 ?? item?.Lt4 ?? 0),
    dtLtLe: Number(item?.dtLtLe ?? item?.DtLtLe ?? 0),
    dtLt12: Number(item?.dtLt12 ?? item?.DtLt12 ?? 0),
    dtLt1: Number(item?.dtLt1 ?? item?.DtLt1 ?? 0),
    dtLt2: Number(item?.dtLt2 ?? item?.DtLt2 ?? 0),
    dtLt3: Number(item?.dtLt3 ?? item?.DtLt3 ?? 0),
    dtLt4: Number(item?.dtLt4 ?? item?.DtLt4 ?? 0),
    revenue: Number(item?.revenue ?? item?.Revenue ?? 0)
  };
}

const PerformanceReport = () => {
  const [data, setData] = useState<PerformanceData[]>([]);
  const [loading, setLoading] = useState(false); // Không tự động load khi mount
  const [error, setError] = useState<string | null>(null);
  /** Các nút tích để nới điều kiện query khi DB thiếu dữ liệu lịch sử trạng thái. */
  const [reportZaloOnly, setReportZaloOnly] = useState(false);
  const [reportExcludeSaleStaff, setReportExcludeSaleStaff] = useState(false);
  const [reportUseInsertedAt, setReportUseInsertedAt] = useState(true);
  const [draggedIndex, setDraggedIndex] = useState<number | null>(null);
  const [dragOverIndex, setDragOverIndex] = useState<number | null>(null);
  const [selectedMonth, setSelectedMonth] = useState<number>(() => {
    // Load từ localStorage nếu có
    const saved = localStorage.getItem('performanceReportMonth');
    if (saved) {
      const month = parseInt(saved, 10);
      if (month >= 1 && month <= 12) return month;
    }
    const now = new Date();
    return now.getMonth() + 1; // 1-12
  });
  const [selectedYear, setSelectedYear] = useState<number>(() => {
    // Load từ localStorage nếu có
    const saved = localStorage.getItem('performanceReportYear');
    if (saved) {
      const year = parseInt(saved, 10);
      if (year >= 2020 && year <= 2100) return year;
    }
    const now = new Date();
    return now.getFullYear();
  });
  const [activeView, setActiveView] = useState<'basic' | 'stats'>('basic'); // 'basic' hoặc 'stats'
  const [showLtConfigModal, setShowLtConfigModal] = useState(false); // Modal để chỉnh sửa combo
  const [editingComboId, setEditingComboId] = useState<number | null>(null); // ID của combo đang được chỉnh sửa
  const [products, setProducts] = useState<any[]>([]); // Danh sách sản phẩm
  const [loadingProducts, setLoadingProducts] = useState(false);
  
  // Cấu hình LT - có thể tùy chỉnh
  const [ltConfig, setLtConfig] = useState(() => {
    // Load từ localStorage hoặc dùng mặc định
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

  // Load dữ liệu khi component mount lần đầu - CHỈ load combo và products, KHÔNG load báo cáo
  useEffect(() => {
    fetchCombosFromDatabase(); // Load combos from database first
    fetchProducts(); // Fetch products when component mounts

    // KHÔNG gọi fetchData() ở đây - chỉ load khi nhấn nút LOAD
  }, []); // Chỉ load 1 lần khi mount

  // Load combos from database
  const fetchCombosFromDatabase = async () => {
    try {
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/combos` : '/api/reports/combos';
      console.log('Loading combos from:', url);
      const response = await axios.get(url);
      console.log('Combos response:', response.data);
      console.log('Response data keys:', Object.keys(response.data || {}));
      
      // Kiểm tra nhiều trường hợp: combos (lowercase) hoặc Combos (uppercase)
      let combosList: any[] = [];
      if (response.data && Array.isArray(response.data.combos)) {
        combosList = response.data.combos;
        console.log('Found combos (lowercase), length:', combosList.length);
      } else if (response.data && Array.isArray(response.data.Combos)) {
        combosList = response.data.Combos;
        console.log('Found Combos (uppercase), length:', combosList.length);
      } else if (Array.isArray(response.data)) {
        combosList = response.data;
        console.log('Response is array, length:', combosList.length);
      }
      
      if (combosList && combosList.length > 0) {
        // Convert database format to frontend format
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
        console.log('✅ Đã load combo từ database:', combos.length);
      } else {
        console.log('ℹ️ Không có combo trong database, sử dụng localStorage');
        // Nếu không có trong database, load từ localStorage
        const saved = localStorage.getItem('ltConfig');
        if (saved) {
          try {
            const parsed = JSON.parse(saved);
            setLtConfig(parsed);
          } catch { }
        }
      }
    } catch (error: any) {
      console.error('❌ Lỗi khi load combo từ database:', error);
      // Fallback to localStorage
      const saved = localStorage.getItem('ltConfig');
      if (saved) {
        try {
          const parsed = JSON.parse(saved);
          setLtConfig(parsed);
        } catch { }
      }
    }
  };

  const fetchProducts = async () => {
    try {
      setLoadingProducts(true);
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      console.log('Fetching products from:', `${apiBaseUrl}/api/reports/products`);
      const response = await axios.get(`${apiBaseUrl}/api/reports/products`);
      console.log('Products response:', response.data);
      console.log('Response data type:', typeof response.data);
      console.log('Response data keys:', Object.keys(response.data || {}));
      
      // Kiểm tra nhiều trường hợp
      let productsList: any[] = [];
      
      if (Array.isArray(response.data)) {
        // Nếu response.data là array trực tiếp
        productsList = response.data;
        console.log('Response is array, length:', productsList.length);
      } else if (response.data && Array.isArray(response.data.Products)) {
        // Backend trả về Products (chữ P hoa)
        productsList = response.data.Products;
        console.log('Found Products (P), length:', productsList.length);
      } else if (response.data && Array.isArray(response.data.products)) {
        // Fallback: nếu là products (chữ p thường)
        productsList = response.data.products;
        console.log('Found products (p), length:', productsList.length);
      } else {
        console.warn('No products found in response:', response.data);
        productsList = [];
      }
      
      setProducts(productsList);
      console.log('Final products count:', productsList.length);
    } catch (err: any) {
      console.error('Error fetching products:', err);
      if (err.response) {
        console.error('Response error:', err.response.data);
      }
      setProducts([]);
    } finally {
      setLoadingProducts(false);
    }
  };

  const fetchData = async () => {
    try {
      setLoading(true);
      setError(null);
      
      // Tạo date cho đầu tháng (00:00:00) và cuối tháng (23:59:59)
      // Sử dụng UTC để đảm bảo backend nhận đúng thời gian
      const fromDate = new Date(Date.UTC(selectedYear, selectedMonth - 1, 1, 0, 0, 0, 0)); // Ngày 1, 00:00:00
      const toDate = new Date(Date.UTC(selectedYear, selectedMonth, 0, 23, 59, 59, 999)); // Ngày cuối tháng, 23:59:59
      
      console.log(`Fetching data for month ${selectedMonth}/${selectedYear}:`, {
        fromDate: fromDate.toISOString(),
        toDate: toDate.toISOString()
      });
      
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      // Không gửi combos trong query string để tránh lỗi 431 (Request Header Too Large)
      // Backend sẽ tự động load combos từ database
      const response = await axios.get(`${apiBaseUrl}/api/reports/performance`, {
        params: {
          fromDate: fromDate.toISOString(),
          toDate: toDate.toISOString(),
          zaloOnly: reportZaloOnly,
          excludeSaleStaff: reportExcludeSaleStaff,
          useInsertedAtForDataReceived: reportUseInsertedAt
        }
      });

      const rawList =
        response.data?.data ??
        response.data?.Data ??
        (Array.isArray(response.data) ? response.data : null);

      if (rawList && Array.isArray(rawList)) {
        let fetchedData = (rawList as any[]).map((row: any, i: number) =>
          normalizePerformanceApiRow(row, i)
        );
        
        // Load saved order from localStorage
        try {
          const savedOrder = localStorage.getItem('performanceReportOrder');
          if (savedOrder) {
            const orderArray: string[] = JSON.parse(savedOrder);
            const orderedData = orderArray
              .map((userId: string) =>
                fetchedData.find(
                  (item: PerformanceData) =>
                    item.userId === userId
                )
              )
              .filter((item): item is PerformanceData => item !== undefined);
            
            const existingUserIds = new Set(orderArray);
            const newItems = fetchedData.filter((item: PerformanceData) => !existingUserIds.has(item.userId));
            
            fetchedData = [...orderedData, ...newItems];
          }
        } catch (err) {
          console.warn('Could not load order from localStorage:', err);
        }
        
        fetchedData.forEach((item: PerformanceData, idx: number) => {
          item.stt = idx + 1;
        });
        
        setData(fetchedData);
        
        // Lưu data vào localStorage để giữ lại khi quay lại từ order-details
        try {
          localStorage.setItem('performanceReportData', JSON.stringify({
            data: fetchedData,
            month: selectedMonth,
            year: selectedYear,
            timestamp: Date.now()
          }));
        } catch (err) {
          console.warn('Could not save data to localStorage:', err);
        }
      } else {
        setData([]);
      }
      setLoading(false);
    } catch (err: any) {
      console.error('Error fetching data:', err);
      const d = err.response?.data;
      const msg = [d?.error ?? d?.Error, d?.detail ?? d?.Detail ?? d?.message ?? d?.Message]
        .filter(Boolean)
        .join(' — ');
      setError(msg || 'Không thể tải dữ liệu. Vui lòng kiểm tra API endpoint.');
      setLoading(false);
    }
  };

  const formatPercentage = (value: number | null | undefined): string => {
    if (value === null || value === undefined || value === 0) return '0.0%';
    return `${value.toFixed(1)}%`;
  };

  const formatCurrency = (value: number | null | undefined): string => {
    if (value === null || value === undefined || value === 0) return '0';
    return new Intl.NumberFormat('vi-VN').format(value);
  };

  const getRowHighlight = (fullName: string): string => {
    const highlighted = ['Trần Thị Nhung', 'Trần Thị Phượng'];
    const greenHighlighted = ['Nguyễn Quỳnh Phương'];
    
    if (highlighted.includes(fullName)) return 'yellow';
    if (greenHighlighted.includes(fullName)) return 'green';
    return '';
  };

  const getRowBgColor = (fullName: string): string => {
    const highlight = getRowHighlight(fullName);
    if (highlight === 'yellow') return '#fef9c3';
    if (highlight === 'green') return '#f0fdf4';
    return '#fef3c7';
  };

  const getCompletionRateClass = (rate: number): string => {
    if (rate >= 10) return 'completion-high';
    if (rate >= 8) return 'completion-medium';
    return '';
  };

  const handleDragStart = (e: React.DragEvent, index: number) => {
    setDraggedIndex(index);
    e.dataTransfer.effectAllowed = 'move';
    e.dataTransfer.setData('text/html', index.toString());
    if (e.currentTarget instanceof HTMLElement) {
      e.currentTarget.style.opacity = '0.5';
    }
  };

  const handleDragEnd = (e: React.DragEvent) => {
    if (e.currentTarget instanceof HTMLElement) {
      e.currentTarget.style.opacity = '1';
    }
    setDraggedIndex(null);
    setDragOverIndex(null);
  };

  const handleDragOver = (e: React.DragEvent, index: number) => {
    e.preventDefault();
    e.dataTransfer.dropEffect = 'move';
    if (draggedIndex !== null && draggedIndex !== index) {
      setDragOverIndex(index);
    }
  };

  const handleDragLeave = () => {
    setDragOverIndex(null);
  };

  const handleDrop = (e: React.DragEvent, dropIndex: number) => {
    e.preventDefault();
    
    if (draggedIndex === null || draggedIndex === dropIndex) {
      setDraggedIndex(null);
      setDragOverIndex(null);
      return;
    }

    const newData = [...data];
    const draggedItem = newData[draggedIndex];
    
    newData.splice(draggedIndex, 1);
    newData.splice(dropIndex, 0, draggedItem);
    
    newData.forEach((item, idx) => {
      item.stt = idx + 1;
    });
    
    setData(newData);
    setDraggedIndex(null);
    setDragOverIndex(null);
    
    try {
      const orderData = newData.map(item => item.userId);
      localStorage.setItem('performanceReportOrder', JSON.stringify(orderData));
    } catch (err) {
      console.warn('Could not save order to localStorage:', err);
    }
  };

  const exportToExcel = () => {
    const excelData: any[] = [];
    
    const headerRow: any[] =
      activeView === 'basic'
        ? [
            'STT',
            'Họ Tên',
            'DATA nhận',
            'Số đơn hoàn',
            'Số đơn hủy',
            'Tỉ lệ hoàn',
            'LT',
            'LT1',
            'LT2',
            'LT3',
            'LT4',
            'Doanh thu'
          ]
        : [
            'STT',
            'Họ Tên',
            'ĐƠN HÀNG',
            'LT Lẻ',
            'DT LT LẺ',
            'LT 1/2',
            'DT LT 1/2',
            'LT1',
            'DT LT1',
            'LT2',
            'DT LT2',
            'LT3',
            'DT LT3',
            'LT4',
            'DT LT4',
            'Doanh thu'
          ];
    excelData.push(headerRow);
    
    data.forEach((row) => {
      const dataRow: any[] =
        activeView === 'basic'
          ? [
              row.stt,
              row.fullName,
              row.totalDataReceived,
              row.completedOrders,
              row.cancelledOrders,
              formatPercentage(row.completionRate),
              row.lt,
              row.lt1,
              row.lt2,
              row.lt3,
              row.lt4,
              formatCurrency(row.revenue)
            ]
          : [
              row.stt,
              row.fullName,
              row.totalOrdersReceived,
              row.ltLe,
              formatCurrency(row.dtLtLe),
              row.lt12,
              formatCurrency(row.dtLt12),
              row.lt1,
              formatCurrency(row.dtLt1),
              row.lt2,
              formatCurrency(row.dtLt2),
              row.lt3,
              formatCurrency(row.dtLt3),
              row.lt4,
              formatCurrency(row.dtLt4),
              formatCurrency(row.revenue)
            ];
      excelData.push(dataRow);
    });
    
    const ws = XLSX.utils.aoa_to_sheet(excelData);
    const wb = XLSX.utils.book_new();
    XLSX.utils.book_append_sheet(wb, ws, 'Báo cáo hiệu suất');
    
    const colWidths =
      activeView === 'basic'
        ? [
            { wch: 5 },
            { wch: 25 },
            { wch: 12 },
            { wch: 12 },
            { wch: 12 },
            { wch: 12 },
            { wch: 8 },
            { wch: 8 },
            { wch: 8 },
            { wch: 8 },
            { wch: 15 }
          ]
        : [
            { wch: 5 },
            { wch: 25 },
            { wch: 10 },
            { wch: 7 },
            { wch: 14 },
            { wch: 7 },
            { wch: 14 },
            { wch: 6 },
            { wch: 14 },
            { wch: 6 },
            { wch: 14 },
            { wch: 6 },
            { wch: 14 },
            { wch: 6 },
            { wch: 14 },
            { wch: 16 }
          ];
    ws['!cols'] = colWidths;
    
    const now = new Date();
    const dateStr = now.toISOString().split('T')[0];
    const filename = `Bao_cao_hieu_suat_${dateStr}.xlsx`;
    
    XLSX.writeFile(wb, filename);
  };

  const getMonthOptions = () => {
    return [
      { value: 1, label: 'Tháng 1' },
      { value: 2, label: 'Tháng 2' },
      { value: 3, label: 'Tháng 3' },
      { value: 4, label: 'Tháng 4' },
      { value: 5, label: 'Tháng 5' },
      { value: 6, label: 'Tháng 6' },
      { value: 7, label: 'Tháng 7' },
      { value: 8, label: 'Tháng 8' },
      { value: 9, label: 'Tháng 9' },
      { value: 10, label: 'Tháng 10' },
      { value: 11, label: 'Tháng 11' },
      { value: 12, label: 'Tháng 12' }
    ];
  };

  const getYearOptions = () => {
    const options = [];
    const now = new Date();
    const currentYear = now.getFullYear();
    // Tạo danh sách từ năm hiện tại trở về trước 5 năm và tương lai 2 năm
    for (let i = -5; i <= 2; i++) {
      const year = currentYear + i;
      options.push({ value: year, label: year.toString() });
    }
    return options;
  };

  const handleMonthChange = (e: React.ChangeEvent<HTMLSelectElement>) => {
    const month = Number(e.target.value);
    setSelectedMonth(month);
    // Lưu vào localStorage
    localStorage.setItem('performanceReportMonth', month.toString());
  };

  const handleYearChange = (e: React.ChangeEvent<HTMLSelectElement>) => {
    const year = Number(e.target.value);
    setSelectedYear(year);
    // Lưu vào localStorage
    localStorage.setItem('performanceReportYear', year.toString());
  };


  const handleSaveLtConfig = async () => {
    try {
      // Lưu vào localStorage (backup)
      localStorage.setItem('ltConfig', JSON.stringify(ltConfig));
      
      // Lưu vào database
      // Nếu không có VITE_API_URL, dùng proxy (relative path)
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/save-combos` : '/api/reports/save-combos';
      console.log('Saving combos to:', url);
      console.log('Combos data:', JSON.stringify(ltConfig.combos, null, 2));
      console.log('Combos count:', ltConfig.combos?.length || 0);
      const response = await axios.post(url, {
        combos: ltConfig.combos
      }, {
        headers: {
          'Content-Type': 'application/json'
        }
      });
      
      if (response.data.Success) {
        console.log('✅ Đã lưu combo vào database:', response.data.Message);
      }
      
      setShowLtConfigModal(false);
      setEditingComboId(null); // Reset editing combo sau khi lưu
      // KHÔNG tự động reload báo cáo - chỉ khi nhấn LOAD mới load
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

  const handleAddCombo = () => {
    const newComboId = Date.now();
    const newCombo = {
      id: newComboId,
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
    // Set editingComboId để chỉ hiển thị combo mới vừa thêm
    setEditingComboId(newComboId);
  };

  const handleRemoveCombo = (comboId: number) => {
    const newConfig = {
      ...ltConfig,
      combos: ltConfig.combos.filter((c: any) => c.id !== comboId)
    };
    setLtConfig(newConfig);
    localStorage.setItem('ltConfig', JSON.stringify(newConfig));
  };

  // Hàm xóa combo từ database (gọi API DELETE)
  const handleDeleteComboFromDatabase = async (comboId: number, comboName: string) => {
    if (!window.confirm(`Bạn có chắc muốn xóa combo "${comboName || `Combo ${comboId}`}"?\n\nHành động này sẽ xóa combo khỏi database và được ghi log với action "XOA_COMBO".`)) {
      return;
    }

    try {
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      // Gửi cả comboId và comboName để đảm bảo tìm được combo (nếu comboId không khớp)
      const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/combos/${comboId}` : `/api/reports/combos/${comboId}`;
      const params = comboName ? { comboName: comboName } : {};
      console.log('Deleting combo:', url, params);
      
      const response = await axios.delete(url, { params });
      console.log('Delete response:', response.status, response.data);
      
      // Kiểm tra status code 200-299 hoặc response có Success = true/success = true
      const isSuccess = response.status >= 200 && response.status < 300;
      const responseData = response.data || {};
      const hasSuccess = responseData.Success === true || responseData.success === true;
      
      if (isSuccess || hasSuccess) {
        const message = responseData.Message || responseData.message || 'Đã xóa combo thành công';
        console.log('✅ Đã xóa combo từ database:', message);
        
        // Cập nhật state và localStorage
        const newConfig = {
          ...ltConfig,
          combos: ltConfig.combos.filter((c: any) => c.id !== comboId)
        };
        setLtConfig(newConfig);
        localStorage.setItem('ltConfig', JSON.stringify(newConfig));
        
        // Reload lại danh sách combo từ database để đồng bộ
        await fetchCombosFromDatabase();
        
        alert('✅ Đã xóa combo thành công! Log đã được ghi vào database với action "XOA_COMBO".');
      } else {
        const errorMsg = responseData.Message || responseData.message || responseData.Error || responseData.error || 'Unknown error';
        alert('❌ Lỗi khi xóa combo: ' + errorMsg);
      }
    } catch (error: any) {
      console.error('❌ Lỗi khi xóa combo từ database:', error);
      console.error('Error response:', error.response?.data);
      
      // Nếu status code là 200-299 nhưng có lỗi trong catch, có thể là do response format
      if (error.response && error.response.status >= 200 && error.response.status < 300) {
        // Có thể backend đã xóa thành công nhưng response format không đúng
        console.log('⚠️ Response status OK nhưng có lỗi, có thể đã xóa thành công');
        
        // Cập nhật state và reload combo từ database
        const newConfig = {
          ...ltConfig,
          combos: ltConfig.combos.filter((c: any) => c.id !== comboId)
        };
        setLtConfig(newConfig);
        localStorage.setItem('ltConfig', JSON.stringify(newConfig));
        await fetchCombosFromDatabase();
        
        alert('✅ Đã xóa combo thành công! (Đã reload từ database)');
      } else {
        // Lỗi thực sự
        const errorMsg = error.response?.data?.Message || error.response?.data?.message || 
                        error.response?.data?.Error || error.response?.data?.error || 
                        error.message || 'Unknown error';
        alert('❌ Lỗi khi xóa combo: ' + errorMsg);
      }
    }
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
              products: [...c.products, { productId: '', variationId: '', minQuantity: 1 }]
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

  const handleUpdateProductInCombo = (
    comboId: number,
    productIndex: number,
    field: string,
    value: string | number,
    additionalUpdates?: { [key: string]: string | number }
  ) => {
    console.log('handleUpdateProductInCombo:', { comboId, productIndex, field, value, additionalUpdates });
    const newConfig = {
      ...ltConfig,
      combos: ltConfig.combos.map((c: any) =>
        c.id === comboId
          ? {
              ...c,
              products: c.products.map((p: any, idx: number) =>
                idx === productIndex 
                  ? { ...p, [field]: value, ...(additionalUpdates || {}) } 
                  : p
              )
            }
          : c
      )
    };
    console.log('New config:', newConfig);
    setLtConfig(newConfig);
    localStorage.setItem('ltConfig', JSON.stringify(newConfig));
    console.log('Saved to localStorage');
  };


  return (
    <div className="performance-report-container">
      <div className="report-header">
        <div className="report-header-left">
          <h1 className="report-main-title">Báo Cáo Hiệu Suất – Pancake Sync</h1>
          <p className="report-subtitle">Làm báo cáo vào ngày 5 hàng tháng</p>
        </div>
        <div className="report-header-right">
          <div className="filter-section">
            <label htmlFor="monthFilter" className="filter-label">Lọc theo:</label>
            <select
              id="monthFilter"
              value={selectedMonth}
              onChange={handleMonthChange}
              className="month-filter-select"
              disabled={loading}
            >
              {getMonthOptions().map(option => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </select>
            <select
              id="yearFilter"
              value={selectedYear}
              onChange={handleYearChange}
              className="month-filter-select"
              disabled={loading}
            >
              {getYearOptions().map(option => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </select>
            <button
              onClick={fetchData}
              className="load-data-btn"
              disabled={loading}
              title="Tải dữ liệu theo tháng/năm đã chọn"
            >
              {loading ? '⏳ Đang tải...' : '🔄 LOAD'}
            </button>
          </div>
          <div className="filter-section report-checkboxes">
            <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, cursor: 'pointer' }}>
              <input
                type="checkbox"
                checked={reportZaloOnly}
                onChange={(e) => setReportZaloOnly(e.target.checked)}
              />
              Chỉ đơn nguồn Zalo
            </label>
            <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, cursor: 'pointer' }}>
              <input
                type="checkbox"
                checked={reportExcludeSaleStaff}
                onChange={(e) => setReportExcludeSaleStaff(e.target.checked)}
              />
              Loại NV tên có sale/ads (và yêu cầu tên có số)
            </label>
            <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, cursor: 'pointer' }}>
              <input
                type="checkbox"
                checked={reportUseInsertedAt}
                onChange={(e) => setReportUseInsertedAt(e.target.checked)}
              />
              DATA theo ngày tạo đơn (khi thiếu lịch sử trạng thái)
            </label>
          </div>
          <div className="view-toggle-buttons">
            <button
              onClick={() => window.location.href = '/combo'}
              className="view-toggle-btn lt-config-btn"
              disabled={loading}
              title="Cấu hình điều kiện tính LT"
            >
              ⚙️ CẤU HÌNH LT
            </button>
            <button
              onClick={() => setActiveView('basic')}
              className={`view-toggle-btn ${activeView === 'basic' ? 'active' : ''}`}
              disabled={loading}
            >
              📋 DATA NHẬN
            </button>
            <button
              onClick={() => setActiveView('stats')}
              className={`view-toggle-btn ${activeView === 'stats' ? 'active' : ''}`}
              disabled={loading}
            >
              📊 DOANH SỐ
            </button>
          </div>
          <button 
            onClick={exportToExcel}
            className="export-excel-btn"
            disabled={loading || data.length === 0}
          >
            <span className="export-icon">📊</span>
            <span>Xuất Excel</span>
          </button>
        </div>
      </div>

      <div className="table-wrapper">
        {loading ? (
          <div className="loading-container">
            <div className="spinner"></div>
            <p>Đang tải dữ liệu...</p>
          </div>
        ) : error ? (
          <div className="error-container">{error}</div>
        ) : (
          <div className="table-wrapper-inner">
            {activeView === 'basic' ? (
              /* Màn hình 1: DATA NHẬN */
              <>
                <h3 className="table-title">DATA NHẬN</h3>
                <div className="table-scroll-container">
                  <table className="performance-table">
                    <thead>
                      <tr className="header-row">
                        <th className="sticky-col-1">STT</th>
                        <th className="sticky-col-2">Họ Tên</th>
                        <th className="data-header">DATA nhận</th>
                        <th className="data-header">Số đơn hoàn</th>
                        <th className="data-header">Số đơn hủy</th>
                        <th className="completion-header">Tỉ lệ hoàn</th>
                      </tr>
                    </thead>
                    <tbody>
                      {data.length === 0 ? (
                        <tr>
                          <td colSpan={6} className="empty-data">
                            Chưa có dữ liệu. Vui lòng chạy sync để tải dữ liệu từ database.
                          </td>
                        </tr>
                      ) : (
                        data.map((row, index) => (
                          <tr
                            key={`${row.userId}-${index}-basic`}
                            className={`data-row ${getRowHighlight(row.fullName)} ${draggedIndex === index ? 'dragging' : ''} ${dragOverIndex === index ? 'drag-over' : ''}`}
                            style={{ backgroundColor: getRowBgColor(row.fullName) }}
                            onDragOver={(e) => handleDragOver(e, index)}
                            onDragLeave={handleDragLeave}
                            onDrop={(e) => handleDrop(e, index)}
                          >
                            <td 
                              className="sticky-col-1 drag-handle"
                              draggable
                              onDragStart={(e) => handleDragStart(e, index)}
                              onDragEnd={handleDragEnd}
                            >
                              <span className="drag-icon">⋮⋮</span>
                              {row.stt}
                            </td>
                            <td className="sticky-col-2">{row.fullName}</td>
                            <td className="data-cell">{row.totalDataReceived}</td>
                            <td className="data-cell">{row.completedOrders}</td>
                            <td className="data-cell">{row.cancelledOrders}</td>
                            <td className={`completion-cell ${getCompletionRateClass(row.completionRate)}`}>
                              {formatPercentage(row.completionRate)}
                            </td>
                          </tr>
                        ))
                      )}
                    </tbody>
                  </table>
                </div>
              </>
            ) : (
              /* Màn hình 2: DOANH SỐ */
              <>
                <h3 className="table-title">DOANH SỐ</h3>
                <div className="table-scroll-container">
                  <table className="performance-table">
                    <thead>
                      <tr className="header-row">
                        <th className="sticky-col-1">STT</th>
                        <th className="sticky-col-2">Họ Tên</th>
                        <th className="data-header">ĐƠN HÀNG</th>
                        <th className="lt-header" style={{ minWidth: '50px', width: '50px' }}>LT Lẻ</th>
                        <th className="lt-header dt-lt-money">DT LT LẺ</th>
                        <th className="lt-header" style={{ minWidth: '50px', width: '50px' }}>LT 1/2</th>
                        <th className="lt-header dt-lt-money">DT LT 1/2</th>
                        <th className="lt-header" style={{ minWidth: '50px', width: '50px' }}>LT1</th>
                        <th className="lt-header dt-lt-money">DT LT1</th>
                        <th className="lt-header" style={{ minWidth: '50px', width: '50px' }}>LT2</th>
                        <th className="lt-header dt-lt-money">DT LT2</th>
                        <th className="lt-header" style={{ minWidth: '50px', width: '50px' }}>LT3</th>
                        <th className="lt-header dt-lt-money">DT LT3</th>
                        <th className="lt-header" style={{ minWidth: '50px', width: '50px' }}>LT4</th>
                        <th className="lt-header dt-lt-money">DT LT4</th>
                        <th className="revenue-header revenue-total">Doanh thu</th>
                      </tr>
                    </thead>
                    <tbody>
                      {data.length === 0 ? (
                        <tr>
                          <td colSpan={16} className="empty-data">
                            Chưa có dữ liệu. Vui lòng chạy sync để tải dữ liệu từ database.
                          </td>
                        </tr>
                      ) : (
                        data.map((row, index) => (
                          <tr
                            key={`${row.userId}-${index}-stats`}
                            className={`data-row ${getRowHighlight(row.fullName)} ${draggedIndex === index ? 'dragging' : ''} ${dragOverIndex === index ? 'drag-over' : ''}`}
                            style={{ backgroundColor: getRowBgColor(row.fullName) }}
                            onDragOver={(e) => handleDragOver(e, index)}
                            onDragLeave={handleDragLeave}
                            onDrop={(e) => handleDrop(e, index)}
                          >
                            <td 
                              className="sticky-col-1 drag-handle"
                              draggable
                              onDragStart={(e) => handleDragStart(e, index)}
                              onDragEnd={handleDragEnd}
                            >
                              <span className="drag-icon">⋮⋮</span>
                              {row.stt}
                            </td>
                            <td className="sticky-col-2">{row.fullName}</td>
                            <td className="data-cell">{row.totalOrdersReceived}</td>
                            <td 
                              className="lt-cell" 
                              style={{ minWidth: '50px', width: '50px', cursor: 'pointer', textDecoration: 'underline' }}
                              onClick={() => {
                                // Tính toán chính xác ngày đầu tháng và cuối tháng giống như fetchData()
                                const fromDate = new Date(Date.UTC(selectedYear, selectedMonth - 1, 1, 0, 0, 0, 0)); // Ngày 1, 00:00:00
                                const toDate = new Date(Date.UTC(selectedYear, selectedMonth, 0, 23, 59, 59, 999)); // Ngày cuối tháng, 23:59:59
                                
                                // Format thành YYYY-MM-DD để truyền vào URL
                                const fromDateStr = fromDate.toISOString().split('T')[0];
                                const toDateStr = toDate.toISOString().split('T')[0];
                                
                                // Mở chi tiết theo nhân viên + tháng, KHÔNG lọc LT để hiển thị đầy đủ
                                // (LT chẵn, LT lẻ, LT 1/2).
                                const url = `/order-details?creatorId=${row.userId}&fromDate=${fromDateStr}&toDate=${toDateStr}&excludeCombo=false&zaloOnly=${reportZaloOnly}&useInsertedAtForDataReceived=${reportUseInsertedAt}`;
                                console.log('Navigating to:', url);
                                window.location.href = url;
                              }}
                              title="Click để xem toàn bộ đơn hàng trong tháng của nhân viên"
                            >
                              {row.ltLe}
                            </td>
                            <td className="revenue-cell dt-lt-money">{formatCurrency(row.dtLtLe)}</td>
                            <td className="lt-cell" style={{ minWidth: '50px', width: '50px' }}>{row.lt12}</td>
                            <td className="revenue-cell dt-lt-money">{formatCurrency(row.dtLt12)}</td>
                            <td className="lt-cell" style={{ minWidth: '50px', width: '50px' }}>{row.lt1}</td>
                            <td className="revenue-cell dt-lt-money">{formatCurrency(row.dtLt1)}</td>
                            <td className="lt-cell" style={{ minWidth: '50px', width: '50px' }}>{row.lt2}</td>
                            <td className="revenue-cell dt-lt-money">{formatCurrency(row.dtLt2)}</td>
                            <td className="lt-cell" style={{ minWidth: '50px', width: '50px' }}>{row.lt3}</td>
                            <td className="revenue-cell dt-lt-money">{formatCurrency(row.dtLt3)}</td>
                            <td className="lt-cell" style={{ minWidth: '50px', width: '50px' }}>{row.lt4}</td>
                            <td className="revenue-cell dt-lt-money">{formatCurrency(row.dtLt4)}</td>
                            <td className="revenue-cell revenue-total">{formatCurrency(row.revenue)}</td>
                          </tr>
                        ))
                      )}
                    </tbody>
                  </table>
                </div>
              </>
            )}
          </div>
        )}
      </div>

    </div>
  );
};

export default PerformanceReport;
