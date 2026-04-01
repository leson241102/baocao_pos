import { useEffect, useMemo, useRef, useState } from 'react';
import axios from 'axios';
import './OrderDetails.css';

interface CheckLtRow {
  id: number;
  /** Mã đơn POS (orders.order_code) */
  orderCode?: string | null;
  insertedAt?: string | null;
  creatorName?: string;
  creatorId?: string;
  customerId?: string;
  customerName?: string;
  customerPhone?: string;
  ltReal?: number | null;
  /** LT người nhập — lưu DB customers.lt_tay */
  ltTay?: number | null;
  /** Ghi chú — lưu DB customers.note */
  note?: string | null;
}

interface UserInput {
  ltUser?: string;
  note?: string;
}

interface CreatorOption {
  id: string;
  name: string;
}

function formatCreatorOptionLabel(c: CreatorOption) {
  return `${c.name} - ${c.id}`;
}

/** Một khách = một ô nhập: dùng customerId; đơn không có khách thì tách theo order id */
function inputKey(row: CheckLtRow): string {
  const cid = row.customerId?.trim();
  return cid || `__order_${row.id}`;
}

const CheckLtRealCustomer = () => {
  const [rows, setRows] = useState<CheckLtRow[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [filterCreatorId, setFilterCreatorId] = useState('');
  const [filterCreatorText, setFilterCreatorText] = useState('');
  const [filterCustomerNameText, setFilterCustomerNameText] = useState('');
  const [creatorOptions, setCreatorOptions] = useState<CreatorOption[]>([]);
  const [showCreatorSuggestions, setShowCreatorSuggestions] = useState(false);
  const [currentPage, setCurrentPage] = useState(1);
  const [pageSize, setPageSize] = useState(50);
  const [ltRealSort, setLtRealSort] = useState<'none' | 'asc' | 'desc'>('none');
  const [createdAtSort, setCreatedAtSort] = useState<'none' | 'asc' | 'desc'>('none');
  const [hideEnteredLtUser, setHideEnteredLtUser] = useState(false);
  const [totalCount, setTotalCount] = useState(0);
  const [hasLoaded, setHasLoaded] = useState(false);
  /** key = customerId hoặc __order_{orderId} — đồng bộ nhiều đơn cùng khách */
  const [inputs, setInputs] = useState<Record<string, UserInput>>({});
  const inputsRef = useRef(inputs);
  inputsRef.current = inputs;
  const [savingKey, setSavingKey] = useState<string | null>(null);

  const fetchRows = async (targetPage = currentPage, targetPageSize = pageSize) => {
    try {
      setLoading(true);
      setError(null);
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/order-details` : '/api/reports/order-details';
      const creatorKeyword = filterCreatorText.trim();
      const customerKeyword = filterCustomerNameText.trim();

      const response = await axios.get(url, {
        params: {
          latestPerCustomer: true,
          page: targetPage,
          pageSize: targetPageSize,
          creatorId: filterCreatorId || undefined,
          creatorName: filterCreatorId ? undefined : (creatorKeyword || undefined),
          customerName: customerKeyword || undefined
        },
        timeout: 120000
      });

      const rawOrders = response.data?.orders ?? response.data ?? [];
      const normalized: CheckLtRow[] = (Array.isArray(rawOrders) ? rawOrders : []).map((o: any) => ({
        id: o.id ?? o.Id ?? 0,
        orderCode: o.orderCode ?? o.OrderCode ?? null,
        insertedAt: o.insertedAt ?? o.InsertedAt ?? null,
        creatorName: o.creatorName ?? o.CreatorName,
        creatorId: o.creatorId ?? o.CreatorId,
        customerId: o.customerId ?? o.CustomerId,
        customerName: o.customerName ?? o.CustomerName,
        customerPhone: o.customerPhone ?? o.CustomerPhone,
        ltReal: o.ltReal ?? o.LtReal ?? null,
        ltTay: o.ltTay ?? o.LtTay ?? null,
        note: o.note ?? o.Note ?? null
      }));

      setRows(normalized);
      setTotalCount(Number(response.data?.totalCount ?? normalized.length));
      setCurrentPage(Number(response.data?.page ?? targetPage));
      setHasLoaded(true);

      const init: Record<string, UserInput> = {};
      for (const r of normalized) {
        const k = inputKey(r);
        if (!init[k]) {
          init[k] = {
            ltUser:
              r.ltTay !== null && r.ltTay !== undefined && !Number.isNaN(Number(r.ltTay))
                ? String(r.ltTay)
                : '',
            note: r.note ?? ''
          };
        }
      }
      setInputs(init);
    } catch (err: any) {
      const message = err.response?.data?.error || err.response?.data?.message || err.message || 'Không thể tải dữ liệu';
      setError(message);
      setRows([]);
      setTotalCount(0);
      setHasLoaded(true);
    } finally {
      setLoading(false);
    }
  };

  const fetchCreatorOptions = async (keyword = '') => {
    try {
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/order-details` : '/api/reports/order-details';
      const response = await axios.get(url, {
        params: {
          latestPerCustomer: true,
          page: 1,
          pageSize: 200,
          creatorName: keyword || undefined
        },
        timeout: 30000
      });

      const rawOrders = response.data?.orders ?? [];
      const map = new Map<string, string>();
      for (const o of rawOrders) {
        const id = (o.creatorId ?? o.CreatorId ?? '').toString().trim();
        const name = (o.creatorName ?? o.CreatorName ?? '').toString().trim();
        if (!id || !name) continue;
        if (!map.has(id)) {
          map.set(id, name);
        }
      }
      const options = Array.from(map.entries())
        .map(([id, name]) => ({ id, name }))
        .sort((a, b) => a.name.localeCompare(b.name, 'vi'));
      setCreatorOptions(options);
    } catch {
      setCreatorOptions([]);
    }
  };

  useEffect(() => {
    const keyword = filterCreatorText.trim();
    if (!showCreatorSuggestions) return;

    const timer = setTimeout(() => {
      void fetchCreatorOptions(keyword);
    }, 250);

    return () => clearTimeout(timer);
  }, [filterCreatorText, showCreatorSuggestions]);

  const totalPages = useMemo(
    () => Math.max(1, Math.ceil(totalCount / pageSize)),
    [totalCount, pageSize]
  );

  const canGoPrev = currentPage > 1 && !loading;
  const canGoNext = currentPage < totalPages && !loading;

  const displayRows = useMemo(() => {
    const sorted = [...rows];
    sorted.sort((a, b) => {
      if (createdAtSort !== 'none') {
        const aTs = a.insertedAt ? new Date(a.insertedAt).getTime() : Number.NaN;
        const bTs = b.insertedAt ? new Date(b.insertedAt).getTime() : Number.NaN;
        const aMissing = Number.isNaN(aTs);
        const bMissing = Number.isNaN(bTs);

        if (!aMissing && !bMissing && aTs !== bTs) {
          return createdAtSort === 'asc' ? aTs - bTs : bTs - aTs;
        }
        if (aMissing !== bMissing) {
          return aMissing ? 1 : -1;
        }
      }

      if (ltRealSort === 'none') return 0;

      const aVal = a.ltReal;
      const bVal = b.ltReal;
      const aMissing = aVal === null || aVal === undefined || Number.isNaN(Number(aVal));
      const bMissing = bVal === null || bVal === undefined || Number.isNaN(Number(bVal));

      // Ưu tiên đưa các dòng không có LT xuống cuối danh sách.
      if (aMissing && bMissing) return 0;
      if (aMissing) return 1;
      if (bMissing) return -1;

      return ltRealSort === 'asc'
        ? Number(aVal) - Number(bVal)
        : Number(bVal) - Number(aVal);
    });
    const filtered = hideEnteredLtUser
      ? sorted.filter((row) => {
          const key = inputKey(row);
          const val = (inputs[key]?.ltUser ?? '').trim();
          return val === '';
        })
      : sorted;

    return filtered;
  }, [rows, ltRealSort, createdAtSort, hideEnteredLtUser, inputs]);

  const enteredLtUserCount = useMemo(
    () => rows.filter((row) => (inputs[inputKey(row)]?.ltUser ?? '').trim() !== '').length,
    [rows, inputs]
  );
  const remainingLtUserCount = Math.max(0, totalCount - enteredLtUserCount);

  const formatDateTime = (value?: string | null) => {
    if (!value) return '-';
    const d = new Date(value);
    if (Number.isNaN(d.getTime())) return '-';
    return d.toLocaleString('vi-VN', {
      hour12: false,
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
      hour: '2-digit',
      minute: '2-digit'
    });
  };

  const updateInput = (row: CheckLtRow, field: 'ltUser' | 'note', value: string) => {
    const k = inputKey(row);
    setInputs((prev) => ({
      ...prev,
      [k]: {
        ...(prev[k] || {}),
        [field]: value
      }
    }));
  };

  const persistCustomerLtNote = async (row: CheckLtRow) => {
    const cid = row.customerId?.trim();
    if (!cid) return;

    const k = inputKey(row);
    const cur = inputsRef.current[k];
    const ltRaw = cur?.ltUser?.trim() ?? '';
    const noteVal = cur?.note ?? '';

    let ltTay: number | null = null;
    if (ltRaw !== '') {
      const n = parseFloat(ltRaw.replace(',', '.'));
      if (Number.isNaN(n)) {
        setError('LT người tính phải là số (hỗ trợ 0.5).');
        return;
      }
      ltTay = n;
    }

    try {
      setSavingKey(k);
      setError(null);
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl
        ? `${apiBaseUrl}/api/reports/customer/${encodeURIComponent(cid)}/check-lt-real`
        : `/api/reports/customer/${encodeURIComponent(cid)}/check-lt-real`;

      await axios.put(
        url,
        { ltTay, note: noteVal === '' ? null : noteVal },
        { timeout: 30000 }
      );
    } catch (err: any) {
      const message = err.response?.data?.error || err.response?.data?.message || err.message || 'Không lưu được';
      setError(message);
    } finally {
      setSavingKey(null);
    }
  };

  return (
    <div className="order-details-container">
      <div className="order-details-header">
        <h1>✅ CHECK LT REAL CUSTOMER</h1>
        <p>Đối soát LT máy tính và LT người dùng nhập</p>
      </div>

      <div className="order-details-controls">
        <div className="control-group">
          <button
            type="button"
            onClick={() => {
              setCurrentPage(1);
              void fetchRows(1);
            }}
            className="refresh-btn"
            disabled={loading}
          >
            {loading ? '⏳ Đang tải...' : '🔄 Tải lại'}
          </button>
          <label style={{ position: 'relative' }}>
            Lọc người tạo đơn:
            <input
              value={filterCreatorText}
              onChange={(e) => {
                setFilterCreatorText(e.target.value);
                setFilterCreatorId('');
                setShowCreatorSuggestions(true);
              }}
              onFocus={() => {
                setShowCreatorSuggestions(true);
                void fetchCreatorOptions(filterCreatorText.trim());
              }}
              onBlur={() => {
                setTimeout(() => setShowCreatorSuggestions(false), 150);
              }}
              className="filter-input"
              placeholder="Nhập tên hoặc mã người tạo..."
            />
            {showCreatorSuggestions && creatorOptions.length > 0 && (
              <div
                style={{
                  position: 'absolute',
                  top: '100%',
                  left: 0,
                  right: 0,
                  zIndex: 50,
                  maxHeight: '220px',
                  overflowY: 'auto',
                  backgroundColor: '#fff',
                  border: '1px solid #d1d5db',
                  borderRadius: '6px',
                  boxShadow: '0 8px 20px rgba(0,0,0,0.12)',
                  marginTop: '4px'
                }}
              >
                {creatorOptions.map((c) => (
                  <div
                    key={c.id}
                    onMouseDown={(e) => {
                      e.preventDefault();
                      setFilterCreatorText(formatCreatorOptionLabel(c));
                      setFilterCreatorId(c.id);
                      setShowCreatorSuggestions(false);
                    }}
                    style={{
                      padding: '8px 10px',
                      cursor: 'pointer',
                      borderBottom: '1px solid #f1f5f9'
                    }}
                  >
                    {formatCreatorOptionLabel(c)}
                  </div>
                ))}
              </div>
            )}
          </label>

            <label style={{ position: 'relative' }}>
              Lọc tên khách hàng:
              <input
                value={filterCustomerNameText}
                onChange={(e) => setFilterCustomerNameText(e.target.value)}
                className="filter-input"
                placeholder="Nhập tên khách..."
              />
            </label>
        </div>
      </div>

      {error && <div className="error-message">❌ {error}</div>}

      <div className="table-wrapper">
        <div className="table-info">
          <span>Tổng số khách: <strong>{totalCount}</strong></span>
          <span style={{ marginLeft: '16px' }}>
            Đã nhập/Còn lại: <strong>{enteredLtUserCount}</strong> / <strong>{remainingLtUserCount}</strong>
          </span>
          <span style={{ marginLeft: '16px' }}>
            Trang <strong>{currentPage}</strong> / {totalPages}
          </span>
          <label style={{ marginLeft: '16px' }}>
            Dòng/trang:
            <select
              value={pageSize}
              onChange={(e) => {
                const next = Number(e.target.value);
                setPageSize(next);
                setCurrentPage(1);
                void fetchRows(1, next);
              }}
              className="filter-select"
              style={{ marginLeft: '6px' }}
            >
              <option value={10}>10</option>
              <option value={50}>50</option>
              <option value={100}>100</option>
              <option value={200}>200</option>
              <option value={500}>500</option>
              <option value={1000}>1000</option>
              <option value={2000}>2000</option>
            </select>
          </label>
          <label style={{ marginLeft: '16px' }}>
            LT máy tính:
            <select
              value={ltRealSort}
              onChange={(e) => setLtRealSort(e.target.value as 'none' | 'asc' | 'desc')}
              className="filter-select"
              style={{ marginLeft: '6px' }}
            >
              <option value="none">Mặc định</option>
              <option value="asc">Tăng dần</option>
              <option value="desc">Giảm dần</option>
            </select>
          </label>
          <label style={{ marginLeft: '16px' }}>
            Ngày tạo:
            <select
              value={createdAtSort}
              onChange={(e) => setCreatedAtSort(e.target.value as 'none' | 'asc' | 'desc')}
              className="filter-select"
              style={{ marginLeft: '6px' }}
            >
              <option value="none">Mặc định</option>
              <option value="asc">Tăng dần</option>
              <option value="desc">Giảm dần</option>
            </select>
          </label>
          <label style={{ marginLeft: '16px', display: 'inline-flex', alignItems: 'center', gap: '6px' }}>
            <input
              type="checkbox"
              checked={hideEnteredLtUser}
              onChange={(e) => setHideEnteredLtUser(e.target.checked)}
            />
            Ẩn khách đã nhập LT người tính
          </label>
          <button
            type="button"
            className="refresh-btn"
            style={{ marginLeft: '12px' }}
            onClick={() => {
              if (!canGoPrev) return;
              const prev = currentPage - 1;
              void fetchRows(prev);
            }}
            disabled={!canGoPrev}
          >
            ◀ Trước
          </button>
          <button
            type="button"
            className="refresh-btn"
            style={{ marginLeft: '8px' }}
            onClick={() => {
              if (!canGoNext) return;
              const next = currentPage + 1;
              void fetchRows(next);
            }}
            disabled={!canGoNext}
          >
            Sau ▶
          </button>
        </div>
        <div className="table-scroll-container">
          <table className="order-details-table">
            <thead>
              <tr>
                <th>Mã đơn (order_code)</th>
                <th>Ngày tạo</th>
                <th>Người tạo đơn</th>
                <th>Tên khách</th>
                <th>SĐT khách</th>
                <th>LT máy tính</th>
                <th>LT người tính</th>
                <th>Note</th>
              </tr>
            </thead>
            <tbody>
              {rows.length === 0 ? (
                <tr>
                  <td colSpan={7} className="empty-data">
                    {loading
                      ? 'Đang tải dữ liệu...'
                      : hasLoaded
                        ? 'Không có dữ liệu'
                        : 'Nhập người tạo đơn (tuỳ chọn) rồi bấm Tải lại để tải dữ liệu'}
                  </td>
                </tr>
              ) : (
                displayRows.map((row) => (
                  <tr key={row.id}>
                    <td className="code-cell" title={`ID: ${row.id}`}>
                      {row.orderCode != null && row.orderCode !== '' ? row.orderCode : row.id || '-'}
                    </td>
                    <td className="time-cell">{formatDateTime(row.insertedAt)}</td>
                    <td className="creator-cell">{row.creatorName || '-'}</td>
                    <td className="name-cell">{row.customerName || '-'}</td>
                    <td className="phone-cell">{row.customerPhone || '-'}</td>
                    <td className="data-cell">{row.ltReal !== null && row.ltReal !== undefined ? row.ltReal : '-'}</td>
                    <td>
                      <input
                        type="number"
                        step="0.5"
                        value={inputs[inputKey(row)]?.ltUser ?? ''}
                        onChange={(e) => updateInput(row, 'ltUser', e.target.value)}
                        onBlur={() => void persistCustomerLtNote(row)}
                        disabled={!row.customerId?.trim() || savingKey === inputKey(row)}
                        title={!row.customerId?.trim() ? 'Đơn không có customer_id — không lưu DB' : 'Lưu vào customers.lt_tay'}
                        style={{ width: '120px', padding: '6px', border: '1px solid #d1d5db', borderRadius: '4px' }}
                        placeholder="Nhập LT"
                      />
                    </td>
                    <td>
                      <input
                        type="text"
                        value={inputs[inputKey(row)]?.note ?? ''}
                        onChange={(e) => updateInput(row, 'note', e.target.value)}
                        onBlur={() => void persistCustomerLtNote(row)}
                        disabled={!row.customerId?.trim() || savingKey === inputKey(row)}
                        title={!row.customerId?.trim() ? 'Đơn không có customer_id — không lưu DB' : 'Lưu vào customers.note'}
                        style={{ width: '260px', padding: '6px', border: '1px solid #d1d5db', borderRadius: '4px' }}
                        placeholder="Nhập ghi chú"
                      />
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
};

export default CheckLtRealCustomer;
