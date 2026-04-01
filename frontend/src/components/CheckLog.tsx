import { useState, useEffect } from 'react';
import axios from 'axios';
import './CheckLog.css';

interface AuditLog {
  id: number;
  createdAt: string;
  userId?: string;
  userName?: string;
  action: string;
  resource?: string;
  ipAddress?: string;
  userAgent?: string;
  requestMethod?: string;
  requestPath?: string;
  statusCode?: number;
  status: string;
  errorMessage?: string;
  details?: string;
}

const CheckLog = () => {
  const [logs, setLogs] = useState<AuditLog[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [limit, setLimit] = useState(200);
  const [fromDate, setFromDate] = useState<string>(() => {
    const date = new Date();
    date.setDate(date.getDate() - 7);
    return date.toISOString().split('T')[0];
  });
  const [toDate, setToDate] = useState<string>(() => {
    const date = new Date();
    date.setDate(date.getDate() + 1);
    return date.toISOString().split('T')[0];
  });
  const [filterAction, setFilterAction] = useState<string>('');
  const [filterIp, setFilterIp] = useState<string>('');
  const [filterStatus, setFilterStatus] = useState<string>('');

  useEffect(() => {
    fetchLogs();
  }, [limit, fromDate, toDate]);

  const fetchLogs = async () => {
    try {
      setLoading(true);
      setError(null);
      
      const apiBaseUrl = import.meta.env.VITE_API_URL || '';
      const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/audit-logs` : '/api/reports/audit-logs';
      
      const params: any = { limit };
      if (fromDate) {
        params.fromDate = fromDate;
      }
      if (toDate) {
        params.toDate = toDate;
      }
      
      const response = await axios.get(url, { 
        params,
        timeout: 60000 // 60 seconds timeout
      });
      
      if (response.data && response.data.logs) {
        setLogs(response.data.logs);
      } else if (Array.isArray(response.data)) {
        setLogs(response.data);
      } else {
        console.warn('Unexpected response format:', response.data);
        setLogs([]);
      }
    } catch (err: any) {
      console.error('Error fetching audit logs:', err);
      const errorMessage = err.response?.data?.error 
        || err.response?.data?.message 
        || err.message 
        || 'Không thể tải audit logs';
      setError(errorMessage);
      setLogs([]);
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

  const getStatusColor = (status: string) => {
    switch (status?.toUpperCase()) {
      case 'SUCCESS':
        return '#10b981'; // green
      case 'FAILED':
        return '#f59e0b'; // yellow
      case 'ERROR':
        return '#ef4444'; // red
      default:
        return '#6b7280'; // gray
    }
  };

  const getActionLabel = (action: string) => {
    const actionMap: { [key: string]: string } = {
      'XEM_BAO_CAO': 'Xem Báo Cáo',
      'LUU_COMBO': 'Lưu Combo',
      'XOA_COMBO': 'Xóa Combo',
      'XEM_COMBO': 'Xem Combo',
      'XEM_SAN_PHAM': 'Xem Sản Phẩm',
      'XUAT_EXCEL': 'Xuất Excel',
      'KIEM_TRA_IP': 'Kiểm Tra IP'
    };
    return actionMap[action] || action;
  };

  const filteredLogs = logs.filter(log => {
    // Lọc theo thời gian
    if (fromDate || toDate) {
      const logDate = new Date(log.createdAt);
      if (fromDate) {
        const from = new Date(fromDate + 'T00:00:00');
        if (logDate < from) return false;
      }
      if (toDate) {
        const to = new Date(toDate + 'T23:59:59');
        if (logDate > to) return false;
      }
    }
    
    // Lọc theo Action
    if (filterAction && !log.action.toLowerCase().includes(filterAction.toLowerCase())) {
      return false;
    }
    // Lọc theo IP
    if (filterIp && (!log.ipAddress || !log.ipAddress.includes(filterIp))) {
      return false;
    }
    // Lọc theo Status
    if (filterStatus && log.status.toLowerCase() !== filterStatus.toLowerCase()) {
      return false;
    }
    return true;
  });

  const uniqueActions = Array.from(new Set(logs.map(log => log.action))).sort();
  const uniqueIps = Array.from(new Set(logs.filter(log => log.ipAddress).map(log => log.ipAddress!))).sort();
  const uniqueStatuses = Array.from(new Set(logs.map(log => log.status))).sort();

  return (
    <div className="check-log-container">
      <div className="check-log-header">
        <h1>📋 Audit Logs - Kiểm Tra Log</h1>
        <p>Xem lịch sử hoạt động của người dùng</p>
      </div>

      <div className="check-log-controls">
        <div className="control-group">
          <label>
            Từ ngày:
            <input
              type="date"
              value={fromDate}
              onChange={(e) => setFromDate(e.target.value)}
              className="date-input"
            />
          </label>
          <label>
            Đến ngày:
            <input
              type="date"
              value={toDate}
              onChange={(e) => setToDate(e.target.value)}
              className="date-input"
            />
          </label>
          <label>
            Giới hạn số lượng:
            <input
              type="number"
              value={limit}
              onChange={(e) => setLimit(Number(e.target.value))}
              min="1"
              max="1000"
              className="limit-input"
            />
          </label>
          <button onClick={fetchLogs} className="refresh-btn" disabled={loading}>
            {loading ? '⏳ Đang tải...' : '🔄 Tải lại'}
          </button>
        </div>

        <div className="filter-group">
          <label>
            Lọc theo Action:
            <select
              value={filterAction}
              onChange={(e) => setFilterAction(e.target.value)}
              className="filter-select"
            >
              <option value="">Tất cả</option>
              {uniqueActions.map(action => (
                <option key={action} value={action}>{getActionLabel(action)}</option>
              ))}
            </select>
          </label>

          <label>
            Lọc theo IP:
            <select
              value={filterIp}
              onChange={(e) => setFilterIp(e.target.value)}
              className="filter-select"
            >
              <option value="">Tất cả</option>
              {uniqueIps.map(ip => (
                <option key={ip} value={ip}>{ip}</option>
              ))}
            </select>
          </label>

          <label>
            Lọc theo Status:
            <select
              value={filterStatus}
              onChange={(e) => setFilterStatus(e.target.value)}
              className="filter-select"
            >
              <option value="">Tất cả</option>
              {uniqueStatuses.map(status => (
                <option key={status} value={status}>{status}</option>
              ))}
            </select>
          </label>

          {(filterAction || filterIp || filterStatus) && (
            <button
              onClick={() => {
                setFilterAction('');
                setFilterIp('');
                setFilterStatus('');
              }}
              className="clear-filter-btn"
            >
              ✖️ Xóa bộ lọc
            </button>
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
            <span>Tổng số log: <strong>{filteredLogs.length}</strong> / {logs.length}</span>
          </div>
          <div className="table-scroll-container">
            <table className="check-log-table">
              <thead>
                <tr>
                  <th>ID</th>
                  <th>Thời gian</th>
                  <th>Action</th>
                  <th>IP Address</th>
                  <th>User Agent</th>
                  <th>Method</th>
                  <th>Path</th>
                  <th>Status</th>
                  <th>Status Code</th>
                  <th>Error</th>
                </tr>
              </thead>
              <tbody>
                {filteredLogs.length === 0 ? (
                  <tr>
                    <td colSpan={10} className="empty-data">
                      {logs.length === 0 ? 'Không có log nào' : 'Không có log nào khớp với bộ lọc'}
                    </td>
                  </tr>
                ) : (
                  filteredLogs.map((log) => (
                    <tr key={log.id}>
                      <td className="id-cell">{log.id}</td>
                      <td className="time-cell">{formatDateTime(log.createdAt)}</td>
                      <td className="action-cell">
                        <span className="action-badge">{getActionLabel(log.action)}</span>
                      </td>
                      <td className="ip-cell">{log.ipAddress || '-'}</td>
                      <td className="user-agent-cell" title={log.userAgent || ''}>
                        {log.userAgent ? (log.userAgent.length > 50 ? log.userAgent.substring(0, 50) + '...' : log.userAgent) : '-'}
                      </td>
                      <td className="method-cell">{log.requestMethod || '-'}</td>
                      <td className="path-cell" title={log.requestPath || ''}>
                        {log.requestPath ? (log.requestPath.length > 30 ? log.requestPath.substring(0, 30) + '...' : log.requestPath) : '-'}
                      </td>
                      <td className="status-cell">
                        <span
                          className="status-badge"
                          style={{ backgroundColor: getStatusColor(log.status) }}
                        >
                          {log.status}
                        </span>
                      </td>
                      <td className="status-code-cell">{log.statusCode || '-'}</td>
                      <td className="error-cell" title={log.errorMessage || ''}>
                        {log.errorMessage ? (log.errorMessage.length > 30 ? log.errorMessage.substring(0, 30) + '...' : log.errorMessage) : '-'}
                      </td>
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

export default CheckLog;

