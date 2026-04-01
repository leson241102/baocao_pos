import { useCallback, useEffect, useMemo, useState } from 'react';
import axios from 'axios';
import './Dashboard.css';

interface DashboardRow {
  userId: string;
  fullName: string;
  totalOrdersReceived: number;
  distinctCustomers: number;
  lt: number;
  ltLe: number;
  lt12: number;
  lt1: number;
  lt2: number;
  lt3: number;
  lt4: number;
  revenue: number;
  completionRate: number;
}

interface EmployeeOrderRow {
  id: number;
  orderCode?: string | null;
  customerPhone?: string | null;
  totalPrice: number;
  ltReal?: number | null;
  creatorName?: string | null;
  insertedAt?: string | null;
}

function normalizeRow(item: any): DashboardRow {
  return {
    userId: String(item?.userId ?? item?.UserId ?? ''),
    fullName: String(item?.fullName ?? item?.FullName ?? ''),
    totalOrdersReceived: Number(item?.totalOrdersReceived ?? item?.TotalOrdersReceived ?? 0),
    distinctCustomers: Number(item?.distinctCustomers ?? item?.DistinctCustomers ?? 0),
    lt: Number(item?.lt ?? item?.Lt ?? 0),
    ltLe: Number(item?.ltLe ?? item?.LtLe ?? 0),
    lt12: Number(item?.lt12 ?? item?.Lt12 ?? 0),
    lt1: Number(item?.lt1 ?? item?.Lt1 ?? 0),
    lt2: Number(item?.lt2 ?? item?.Lt2 ?? 0),
    lt3: Number(item?.lt3 ?? item?.Lt3 ?? 0),
    lt4: Number(item?.lt4 ?? item?.Lt4 ?? 0),
    revenue: Number(item?.revenue ?? item?.Revenue ?? 0),
    completionRate: Number(item?.completionRate ?? item?.CompletionRate ?? 0)
  };
}

function normalizeEmployeeOrder(item: any): EmployeeOrderRow {
  const ins = item?.insertedAt ?? item?.InsertedAt;
  return {
    id: Number(item?.id ?? item?.Id ?? 0),
    orderCode: item?.orderCode ?? item?.OrderCode ?? null,
    customerPhone: item?.customerPhone ?? item?.CustomerPhone ?? null,
    totalPrice: Number(item?.totalPrice ?? item?.TotalPrice ?? 0),
    ltReal: item?.ltReal ?? item?.LtReal ?? null,
    creatorName: item?.creatorName ?? item?.CreatorName ?? null,
    insertedAt: ins != null ? String(ins) : null
  };
}

function orderMatchesByField(order: EmployeeOrderRow, raw: string, field: OrderFilterField): boolean {
  const q = raw.trim();
  if (!q) return true;

  const lower = q.toLowerCase();
  if (field === 'orderCode') {
    const code = String(order.orderCode ?? '').toLowerCase();
    const idStr = String(order.id ?? '').toLowerCase();
    return code.includes(lower) || idStr.includes(lower);
  }

  if (field === 'phone') {
    const phone = String(order.customerPhone ?? '').replace(/\s/g, '').toLowerCase();
    const phoneQ = lower.replace(/\s/g, '');
    return phoneQ.length > 0 && phone.includes(phoneQ);
  }

  // lt_real (số) - match theo string hoặc match số tuyệt đối
  if (order.ltReal === null || order.ltReal === undefined) return false;
  const ltStr = String(order.ltReal).toLowerCase();
  if (ltStr.includes(lower)) return true;

  const num = parseFloat(q.replace(',', '.'));
  return !Number.isNaN(num) && Number(order.ltReal) === num;
}

function formatInsertedAtVi(iso: string | null | undefined): string {
  if (!iso) return '-';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return String(iso);
  return new Intl.DateTimeFormat('vi-VN', {
    dateStyle: 'short',
    timeStyle: 'short'
  }).format(d);
}

type OrderFilterField = 'orderCode' | 'phone' | 'ltReal';

type RevenueGrowthPreset = 'day7' | 'month6';

type RevenueGrowthSource = 'preset' | 'custom';

interface RevenueGrowthItem {
  key: string;
  label: string;
  revenue: number;
}

function normalizeRevenueGrowthItem(item: any): RevenueGrowthItem {
  return {
    key: String(item?.key ?? item?.Key ?? ''),
    label: String(item?.label ?? item?.Label ?? ''),
    revenue: Number(item?.revenue ?? item?.Revenue ?? 0)
  };
}

async function loadEmployeeRevenueBreakdownApi(
  reportYm: string,
  userId: string
): Promise<{ items: RevenueGrowthItem[]; total: number; error: string | null }> {
  const period = yearMonthToFromToDayVn(reportYm);
  if (!period) return { items: [], total: 0, error: 'Tháng không hợp lệ' };
  try {
    const apiBaseUrl = normalizeApiBaseUrl(
      (import.meta.env.VITE_API_URL as string | undefined) ||
        (import.meta.env.VITE_API_BASE_URL as string | undefined) ||
        ''
    );
    const url = apiBaseUrl
      ? `${apiBaseUrl}/api/reports/employee-revenue-breakdown`
      : '/api/reports/employee-revenue-breakdown';
    const response = await axios.get(url, {
      params: {
        creatorId: userId,
        fromDayVn: period.fromDayVn,
        toDayVn: period.toDayVn,
        useInsertedAtForDataReceived: false,
        zaloOnly: true
      },
      timeout: 60000
    });
    const list = response.data?.items ?? response.data?.Items ?? [];
    const items = (Array.isArray(list) ? list : []).map(normalizeRevenueGrowthItem);
    return {
      items,
      total: Number(response.data?.total ?? response.data?.Total ?? 0),
      error: null
    };
  } catch (err: any) {
    const message =
      err.response?.data?.error ||
      err.response?.data?.message ||
      err.message ||
      'Không thể tải biểu đồ nhân viên';
    return { items: [], total: 0, error: message };
  }
}

function getVnCalendarYmd(): { y: number; m: number; d: number } {
  const parts = new Intl.DateTimeFormat('en-CA', {
    timeZone: 'Asia/Ho_Chi_Minh',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit'
  }).formatToParts(new Date());
  const get = (type: string) => Number(parts.find((p) => p.type === type)?.value ?? 0);
  return { y: get('year'), m: get('month'), d: get('day') };
}

function currentVnYearMonth(): string {
  const { y, m } = getVnCalendarYmd();
  return `${y}-${String(m).padStart(2, '0')}`;
}

function yearMonthToFromToDayVn(value: string): { fromDayVn: string; toDayVn: string } | null {
  if (!/^\d{4}-\d{2}$/.test(value)) return null;
  const [ys, ms] = value.split('-');
  const y = Number(ys);
  const mo = Number(ms);
  if (y < 2000 || y > 2100 || mo < 1 || mo > 12) return null;
  const lastDay = new Date(y, mo, 0).getDate();
  return {
    fromDayVn: `${ys}-${ms}-01`,
    toDayVn: `${ys}-${ms}-${String(lastDay).padStart(2, '0')}`
  };
}

function vnRollingLastNDays(dayCount: number): { from: string; to: string } {
  const { y, m, d } = getVnCalendarYmd();
  const end = new Date(Date.UTC(y, m - 1, d));
  const start = new Date(end);
  start.setUTCDate(end.getUTCDate() - (dayCount - 1));
  const fmt = (dt: Date) =>
    `${dt.getUTCFullYear()}-${String(dt.getUTCMonth() + 1).padStart(2, '0')}-${String(dt.getUTCDate()).padStart(2, '0')}`;
  return { from: fmt(start), to: fmt(end) };
}

function rangeInclusiveDayCount(fromDay: string, toDay: string): number | null {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(fromDay) || !/^\d{4}-\d{2}-\d{2}$/.test(toDay) || fromDay > toDay) return null;
  const [fy, fm, fd] = fromDay.split('-').map(Number);
  const [ty, tm, td] = toDay.split('-').map(Number);
  const a = Date.UTC(fy, fm - 1, fd);
  const b = Date.UTC(ty, tm - 1, td);
  return Math.round((b - a) / 86400000) + 1;
}

function buildFallbackRevenueGrowthItems(
  preset: RevenueGrowthPreset,
  range?: { fromDay: string; toDay: string }
): RevenueGrowthItem[] {
  if (
    range?.fromDay &&
    range?.toDay &&
    /^\d{4}-\d{2}-\d{2}$/.test(range.fromDay) &&
    /^\d{4}-\d{2}-\d{2}$/.test(range.toDay) &&
    range.fromDay <= range.toDay
  ) {
    const span = rangeInclusiveDayCount(range.fromDay, range.toDay);
    if (span !== null && span >= 31) {
      const [fy, fm] = range.fromDay.split('-').map(Number);
      const [ty, tm] = range.toDay.split('-').map(Number);
      const out: RevenueGrowthItem[] = [];
      let y = fy;
      let mo = fm;
      let guard = 0;
      while ((y < ty || (y === ty && mo <= tm)) && guard++ < 24) {
        const mm = String(mo).padStart(2, '0');
        out.push({
          key: `${y}-${mm}`,
          label: `${mm}/${y}`,
          revenue: 0
        });
        mo += 1;
        if (mo > 12) {
          mo = 1;
          y += 1;
        }
      }
      return out;
    }
    const out: RevenueGrowthItem[] = [];
    const [fy, fm, fd0] = range.fromDay.split('-').map(Number);
    const [ty, tm, td0] = range.toDay.split('-').map(Number);
    let cur = new Date(Date.UTC(fy, fm - 1, fd0));
    const end = new Date(Date.UTC(ty, tm - 1, td0));
    let guard = 0;
    while (cur <= end && guard++ < 400) {
      const yy = cur.getUTCFullYear();
      const mm = String(cur.getUTCMonth() + 1).padStart(2, '0');
      const dd = String(cur.getUTCDate()).padStart(2, '0');
      out.push({
        key: `${yy}-${mm}-${dd}`,
        label: `${dd}/${mm}/${yy}`,
        revenue: 0
      });
      cur = new Date(cur.getTime() + 86400000);
    }
    return out;
  }
  const { y, m, d } = getVnCalendarYmd();
  if (preset === 'day7') {
    const out: RevenueGrowthItem[] = [];
    const end = new Date(Date.UTC(y, m - 1, d));
    for (let i = 6; i >= 0; i--) {
      const dt = new Date(end);
      dt.setUTCDate(end.getUTCDate() - i);
      const yy = dt.getUTCFullYear();
      const mm = String(dt.getUTCMonth() + 1).padStart(2, '0');
      const dd = String(dt.getUTCDate()).padStart(2, '0');
      out.push({
        key: `${yy}-${mm}-${dd}`,
        label: `${dd}/${mm}/${yy}`,
        revenue: 0
      });
    }
    return out;
  }
  const span = 6;
  const out: RevenueGrowthItem[] = [];
  const first = new Date(Date.UTC(y, m - 1, 1));
  first.setUTCMonth(first.getUTCMonth() - (span - 1));
  for (let i = 0; i < span; i++) {
    const dt = new Date(Date.UTC(first.getUTCFullYear(), first.getUTCMonth() + i, 1));
    const yy = dt.getUTCFullYear();
    const mm = String(dt.getUTCMonth() + 1).padStart(2, '0');
    out.push({
      key: `${yy}-${mm}`,
      label: `${mm}/${yy}`,
      revenue: 0
    });
  }
  return out;
}

function normalizeApiBaseUrl(base: string): string {
  return base.replace(/\/+$/, '');
}

function coerceApiJsonPayload(data: unknown): unknown {
  if (typeof data === 'string') {
    const s = data.trim();
    if (s.startsWith('{') || s.startsWith('[')) {
      try {
        return JSON.parse(s) as unknown;
      } catch {
        return data;
      }
    }
    return data;
  }
  return data;
}

function isLikelyHtmlApiResponse(data: unknown): boolean {
  if (typeof data !== 'string') return false;
  const s = data.slice(0, 200).toLowerCase();
  return s.includes('<!doctype') || s.includes('<html');
}

function findNestedRevenueItems(data: unknown, depth = 0): unknown[] | null {
  if (depth > 8 || data == null) return null;
  if (Array.isArray(data)) {
    if (
      data.length > 0 &&
      typeof data[0] === 'object' &&
      data[0] != null &&
      ('revenue' in (data[0] as object) || 'Revenue' in (data[0] as object))
    ) {
      return data;
    }
    return null;
  }
  if (typeof data !== 'object') return null;
  for (const v of Object.values(data as Record<string, unknown>)) {
    const found = findNestedRevenueItems(v, depth + 1);
    if (found) return found;
  }
  return null;
}

function extractRevenueGrowthList(data: unknown): unknown[] {
  const coerced = coerceApiJsonPayload(data);
  if (coerced == null) return [];
  if (isLikelyHtmlApiResponse(coerced)) return [];
  if (typeof coerced !== 'object') return [];
  const root = coerced as Record<string, unknown>;
  const inner =
    root.data && typeof root.data === 'object'
      ? (root.data as Record<string, unknown>)
      : root.result && typeof root.result === 'object'
        ? (root.result as Record<string, unknown>)
        : root;
  const list = inner.items ?? inner.Items;
  if (Array.isArray(list) && list.length > 0) return list;
  if (Array.isArray(list)) return list;
  const nested = findNestedRevenueItems(root);
  return nested ?? [];
}

function formatReportMonthLabel(ym: string): string {
  if (!/^\d{4}-\d{2}$/.test(ym)) return ym;
  const [y, m] = ym.split('-');
  return `Tháng ${Number(m)}/${y}`;
}

const Dashboard = () => {
  const [reportYearMonth, setReportYearMonth] = useState(() => currentVnYearMonth());
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [rows, setRows] = useState<DashboardRow[]>([]);
  const [selectedEmployee, setSelectedEmployee] = useState<DashboardRow | null>(null);
  const [employeeModalOpen, setEmployeeModalOpen] = useState(false);
  const [employeeChartItems, setEmployeeChartItems] = useState<RevenueGrowthItem[]>([]);
  const [employeeChartLoading, setEmployeeChartLoading] = useState(false);
  const [employeeChartError, setEmployeeChartError] = useState<string | null>(null);
  const [employeeChartTotal, setEmployeeChartTotal] = useState(0);
  const [selectedBucketKey, setSelectedBucketKey] = useState<string | null>(null);
  const [employeeOrders, setEmployeeOrders] = useState<EmployeeOrderRow[]>([]);
  const [ordersLoading, setOrdersLoading] = useState(false);
  const [orderQuickFilter, setOrderQuickFilter] = useState('');
  const [orderFilterField, setOrderFilterField] = useState<OrderFilterField>('orderCode');
  const [revenueGrowthPreset, setRevenueGrowthPreset] = useState<RevenueGrowthPreset>('day7');
  const [revenueGrowthSource, setRevenueGrowthSource] = useState<RevenueGrowthSource>('preset');
  const [rgFromDay, setRgFromDay] = useState(() => vnRollingLastNDays(7).from);
  const [rgToDay, setRgToDay] = useState(() => vnRollingLastNDays(7).to);
  const [revenueGrowthItems, setRevenueGrowthItems] = useState<RevenueGrowthItem[]>([]);
  const [revenueGrowthTotal, setRevenueGrowthTotal] = useState(0);
  const [revenueGrowthLoading, setRevenueGrowthLoading] = useState(false);
  const [revenueGrowthError, setRevenueGrowthError] = useState<string | null>(null);
  const [dataLoadedOnce, setDataLoadedOnce] = useState(false);

  const fetchDashboardData = async (): Promise<boolean> => {
    try {
      setLoading(true);
      setError(null);
      const range = yearMonthToFromToDayVn(reportYearMonth);
      if (!range) {
        setError('Tháng/năm lọc không hợp lệ.');
        setRows([]);
        return false;
      }
      const { fromDayVn, toDayVn } = range;
      const apiBaseUrl = normalizeApiBaseUrl(
        (import.meta.env.VITE_API_URL as string | undefined) ||
          (import.meta.env.VITE_API_BASE_URL as string | undefined) ||
          ''
      );
      const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/performance` : '/api/reports/performance';
      const response = await axios.get(url, {
        params: {
          fromDayVn,
          toDayVn,
          useInsertedAtForDataReceived: false,
          zaloOnly: true
        },
        timeout: 60000
      });

      const list =
        response.data?.data ??
        response.data?.Data ??
        (Array.isArray(response.data) ? response.data : []);
      const normalized = (Array.isArray(list) ? list : []).map(normalizeRow);
      setRows(normalized);
      let preserved: DashboardRow | null = null;
      setSelectedEmployee((prev) => {
        if (!prev) {
          return null;
        }
        const next = normalized.find((r) => r.userId === prev.userId) ?? null;
        preserved = next;
        return next;
      });
      if (preserved) {
        setEmployeeChartLoading(true);
        setEmployeeChartError(null);
        setSelectedBucketKey(null);
        setEmployeeOrders([]);
        const br = await loadEmployeeRevenueBreakdownApi(reportYearMonth, preserved.userId);
        if (br.error) {
          setEmployeeChartError(br.error);
          setEmployeeChartItems([]);
          setEmployeeChartTotal(0);
        } else {
          setEmployeeChartItems(br.items);
          setEmployeeChartTotal(br.total);
        }
        setEmployeeChartLoading(false);
      } else {
        setEmployeeChartItems([]);
        setEmployeeChartTotal(0);
        setEmployeeChartError(null);
        setSelectedBucketKey(null);
        setEmployeeOrders([]);
      }
      return true;
    } catch (err: any) {
      const message =
        err.response?.data?.error ||
        err.response?.data?.message ||
        err.message ||
        'Không thể tải dữ liệu dashboard';
      setError(message);
      setRows([]);
      return false;
    } finally {
      setLoading(false);
    }
  };

  const handleLoadDashboard = async () => {
    const ok = await fetchDashboardData();
    if (ok) setDataLoadedOnce(true);
  };

  const fetchRevenueGrowth = useCallback(
    async (opts?: { useCustomRange?: boolean; fromDay?: string; toDay?: string }) => {
      if (!dataLoadedOnce) return;
      const useCustom =
        opts?.useCustomRange !== undefined
          ? opts.useCustomRange
          : revenueGrowthSource === 'custom';
      const from = opts?.fromDay ?? rgFromDay;
      const to = opts?.toDay ?? rgToDay;
      try {
        setRevenueGrowthLoading(true);
        setRevenueGrowthError(null);
        if (useCustom) {
          if (!/^\d{4}-\d{2}-\d{2}$/.test(from) || !/^\d{4}-\d{2}-\d{2}$/.test(to) || from > to) {
            setRevenueGrowthError('Khoảng ngày không hợp lệ (yyyy-mm-dd, từ ≤ đến).');
            setRevenueGrowthItems([]);
            setRevenueGrowthTotal(0);
            return;
          }
          const span = rangeInclusiveDayCount(from, to);
          if (span === null || span > 366) {
            setRevenueGrowthError('Khoảng ngày tối đa 366 ngày.');
            setRevenueGrowthItems([]);
            setRevenueGrowthTotal(0);
            return;
          }
        }
        const apiBaseUrl = normalizeApiBaseUrl(
          (import.meta.env.VITE_API_URL as string | undefined) ||
            (import.meta.env.VITE_API_BASE_URL as string | undefined) ||
            ''
        );
        const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/revenue-growth` : '/api/reports/revenue-growth';
        const params: Record<string, string | number | boolean> = {
          useInsertedAtForDataReceived: false,
          zaloOnly: true,
          excludeSaleStaff: true
        };
        if (useCustom) {
          params.mode = 'day';
          params.fromDayVn = from;
          params.toDayVn = to;
        } else if (revenueGrowthPreset === 'day7') {
          params.mode = 'day';
        } else {
          params.mode = 'month';
          params.monthSpan = 6;
        }
        const response = await axios.get(url, {
          params,
          timeout: 60000
        });
        const raw = response.data;
        const contentType = String(response.headers?.['content-type'] ?? '');
        if (contentType.includes('text/html') || isLikelyHtmlApiResponse(raw)) {
          setRevenueGrowthError(
            'API trả về HTML thay vì JSON (thường do SPA fallback hoặc sai URL). Đảm bảo backend có route GET /api/reports/revenue-growth và proxy /api trỏ đúng cổng (ví dụ http://localhost:3000). Khởi động lại API sau khi build.'
          );
          setRevenueGrowthItems([]);
          setRevenueGrowthTotal(0);
          return;
        }
        const body = coerceApiJsonPayload(raw);
        const list = extractRevenueGrowthList(body);
        const normalized = (Array.isArray(list) ? list : []).map(normalizeRevenueGrowthItem);
        if (normalized.length === 0) {
          setRevenueGrowthError(
            'Không đọc được mảng items từ phản hồi API. Kiểm tra Network (F12): URL phải trả JSON có trường items. Nếu 404, cập nhật bản backend mới có endpoint revenue-growth.'
          );
          setRevenueGrowthItems([]);
          setRevenueGrowthTotal(0);
          return;
        }
        setRevenueGrowthItems(normalized);
        const payload = body && typeof body === 'object' ? (body as Record<string, unknown>) : {};
        const inner =
          payload.data && typeof payload.data === 'object'
            ? (payload.data as Record<string, unknown>)
            : payload.result && typeof payload.result === 'object'
              ? (payload.result as Record<string, unknown>)
              : payload;
        const t = inner.total ?? inner.Total ?? payload.total ?? payload.Total;
        setRevenueGrowthTotal(Number(t ?? 0));
      } catch (err: any) {
        const message =
          err.response?.data?.error ||
          err.response?.data?.message ||
          err.message ||
          'Không thể tải tăng trưởng doanh thu';
        setRevenueGrowthError(message);
        setRevenueGrowthItems([]);
        setRevenueGrowthTotal(0);
      } finally {
        setRevenueGrowthLoading(false);
      }
    },
    [dataLoadedOnce, revenueGrowthSource, revenueGrowthPreset, rgFromDay, rgToDay]
  );

  const handleApplyCustomRange = () => {
    setRevenueGrowthSource('custom');
    void fetchRevenueGrowth({ useCustomRange: true, fromDay: rgFromDay, toDay: rgToDay });
  };

  const fetchEmployeeBreakdownForEmployee = async (employee: DashboardRow) => {
    setEmployeeChartLoading(true);
    setEmployeeChartError(null);
    setSelectedBucketKey(null);
    setEmployeeOrders([]);
    setOrderQuickFilter('');
    const br = await loadEmployeeRevenueBreakdownApi(reportYearMonth, employee.userId);
    if (br.error) {
      setEmployeeChartError(br.error);
      setEmployeeChartItems([]);
      setEmployeeChartTotal(0);
    } else {
      setEmployeeChartItems(br.items);
      setEmployeeChartTotal(br.total);
    }
    setEmployeeChartLoading(false);
  };

  const fetchEmployeeOrdersForBucket = async (employee: DashboardRow, bucketKey: string) => {
    // bucketKey có thể là:
    // - yyyy-MM-dd (key theo ngày)
    // - yyyy-MM (key theo tháng)
    // - MM/yyyy (label, một số trường hợp)
    let fromDayVn: string | null = null;
    let toDayVn: string | null = null;

    if (/^\d{4}-\d{2}-\d{2}$/.test(bucketKey)) {
      fromDayVn = bucketKey;
      toDayVn = bucketKey;
    } else if (/^\d{4}-\d{2}$/.test(bucketKey)) {
      const [ys, ms] = bucketKey.split('-');
      const y = Number(ys);
      const mo = Number(ms);
      const lastDay = new Date(y, mo, 0).getDate();
      fromDayVn = `${ys}-${ms}-01`;
      toDayVn = `${ys}-${ms}-${String(lastDay).padStart(2, '0')}`;
    } else {
      const m1 = bucketKey.trim().match(/^(\d{2})\/(\d{4})$/);
      if (m1) {
        const ms = m1[1];
        const ys = m1[2];
        const y = Number(ys);
        const mo = Number(ms);
        const lastDay = new Date(y, mo, 0).getDate();
        fromDayVn = `${ys}-${ms}-01`;
        toDayVn = `${ys}-${ms}-${String(lastDay).padStart(2, '0')}`;
      }
    }

    if (!fromDayVn || !toDayVn) return;
    try {
      setOrdersLoading(true);
      setOrderQuickFilter('');
      const apiBaseUrl = normalizeApiBaseUrl(
        (import.meta.env.VITE_API_URL as string | undefined) ||
          (import.meta.env.VITE_API_BASE_URL as string | undefined) ||
          ''
      );
      const url = apiBaseUrl ? `${apiBaseUrl}/api/reports/order-details` : '/api/reports/order-details';
      const response = await axios.get(url, {
        params: {
          creatorId: employee.userId,
          fromDayVn,
          toDayVn,
          useInsertedAtForDataReceived: false,
          zaloOnly: true,
          limit: 2000
        },
        timeout: 120000
      });
      const list = response.data?.orders ?? response.data ?? [];
      setEmployeeOrders((Array.isArray(list) ? list : []).map(normalizeEmployeeOrder));
    } catch {
      setEmployeeOrders([]);
    } finally {
      setOrdersLoading(false);
    }
  };

  const handleSelectTopEmployee = (row: DashboardRow) => {
    setSelectedEmployee(row);
    setEmployeeModalOpen(true);
    void fetchEmployeeBreakdownForEmployee(row);
  };

  const closeEmployeeModal = () => {
    setEmployeeModalOpen(false);
    setSelectedEmployee(null);
    setSelectedBucketKey(null);
    setEmployeeChartItems([]);
    setEmployeeChartTotal(0);
    setEmployeeChartError(null);
    setEmployeeOrders([]);
    setOrdersLoading(false);
    setOrderQuickFilter('');
  };

  const handleSelectEmployeeBucket = (row: DashboardRow, bucketKey: string) => {
    setSelectedBucketKey(bucketKey);
    void fetchEmployeeOrdersForBucket(row, bucketKey);
  };

  useEffect(() => {
    if (!dataLoadedOnce) return;
    if (revenueGrowthSource === 'custom') return;
    void fetchRevenueGrowth();
  }, [dataLoadedOnce, revenueGrowthPreset, revenueGrowthSource, fetchRevenueGrowth]);

  const view = useMemo(() => {
    const totalRevenue = rows.reduce((sum, r) => sum + r.revenue, 0);
    const totalOrders = rows.reduce((sum, r) => sum + r.totalOrdersReceived, 0);

    const topRevenue = [...rows]
      .sort((a, b) => b.revenue - a.revenue)
      .slice(0, 10);

    const maxRevenue = topRevenue[0]?.revenue ?? 0;

    return {
      totalRevenue,
      totalOrders,
      topRevenue,
      maxRevenue
    };
  }, [rows]);

  const formatMoney = (value: number) => new Intl.NumberFormat('vi-VN').format(Math.round(value));

  const customRangeDayCount = rangeInclusiveDayCount(rgFromDay, rgToDay);

  const revenueGrowthDisplayItems = useMemo(() => {
    if (!dataLoadedOnce) return [];
    if (revenueGrowthItems.length > 0) return revenueGrowthItems;
    if (revenueGrowthSource === 'custom')
      return buildFallbackRevenueGrowthItems(revenueGrowthPreset, { fromDay: rgFromDay, toDay: rgToDay });
    return buildFallbackRevenueGrowthItems(revenueGrowthPreset);
  }, [dataLoadedOnce, revenueGrowthItems, revenueGrowthPreset, revenueGrowthSource, rgFromDay, rgToDay]);

  const revenueGrowthMax = useMemo(() => {
    if (revenueGrowthDisplayItems.length === 0) return 1;
    return Math.max(...revenueGrowthDisplayItems.map((i) => i.revenue), 1);
  }, [revenueGrowthDisplayItems]);

  const employeeChartMax = useMemo(() => {
    if (employeeChartItems.length === 0) return 1;
    return Math.max(...employeeChartItems.map((i) => i.revenue), 1);
  }, [employeeChartItems]);

  const filteredEmployeeOrders = useMemo(
    () =>
      employeeOrders.filter((o) => orderMatchesByField(o, orderQuickFilter, orderFilterField)),
    [employeeOrders, orderQuickFilter, orderFilterField]
  );

  const orderFilterPlaceholder =
    orderFilterField === 'orderCode'
      ? 'Nhập mã đơn...'
      : orderFilterField === 'phone'
        ? 'Nhập SĐT...'
        : 'Nhập lt_real...';

  const selectedBucketLabel = useMemo(() => {
    if (!selectedBucketKey) return '';
    const it = employeeChartItems.find((x) => x.key === selectedBucketKey);
    return it?.label ?? selectedBucketKey;
  }, [selectedBucketKey, employeeChartItems]);

  return (
    <div className="dashboard-page">
      <div className="dashboard-header">
        <div>
          <h1>📈 Dashboard Thống Kê</h1>
          <p>
            <strong>Chọn tháng/năm</strong> (lịch Việt Nam) áp dụng cho KPI, Top nhân viên, biểu đồ theo ngày/tháng và đơn chi tiết — cùng
            quy tắc với màn <strong>Báo cáo hiệu suất / doanh số</strong>: chỉ Zalo; có xác nhận (<code>new_status=1</code>)
            trong tháng đó; trạng thái <strong>đã nhận (3)</strong>; <strong>không</strong> tính hoàn / hủy (6, 7). Truy
            vấn DB theo UTC. Bấm <strong>Tải Dashboard</strong> sau khi chọn tháng.
          </p>
        </div>
        <div className="dashboard-filters">
          <label className="dashboard-date-field">
            <span>Tháng báo cáo</span>
            <input
              type="month"
              value={reportYearMonth}
              onChange={(e) => setReportYearMonth(e.target.value)}
            />
          </label>
          <button
            type="button"
            className="dashboard-load-btn"
            onClick={() => void handleLoadDashboard()}
            disabled={loading || revenueGrowthLoading}
          >
            {loading || revenueGrowthLoading ? 'Đang tải...' : 'Tải Dashboard'}
          </button>
        </div>
      </div>

      {error && <div className="dashboard-error">❌ {error}</div>}

      <div className="dashboard-kpis">
        <div className="kpi-card revenue">
          <div className="kpi-title">Tổng doanh thu</div>
          <div className="kpi-value">{formatMoney(view.totalRevenue)}</div>
        </div>
        <div className="kpi-card orders">
          <div className="kpi-title">Tổng đơn hàng</div>
          <div className="kpi-value">{view.totalOrders}</div>
        </div>
      </div>

      <section className="dashboard-panel revenue-growth-panel">
        <div className="revenue-growth-head">
          <div>
            <h3 className="revenue-growth-title">Tăng trưởng doanh thu</h3>
            <p className="revenue-growth-sub">
              <span className="revenue-growth-scope-note">
                Phần này <strong>không</strong> dùng tháng báo cáo phía trên. Chỉ chọn <strong>một</strong> trong hai:{' '}
                <strong>Theo mẫu</strong> (7 ngày hoặc 6 tháng lùi từ hôm nay, lịch VN) hoặc <strong>khoảng tùy chọn</strong> (tối đa
                366 ngày; dưới 31 ngày hiển thị theo ngày, từ 31 ngày hiển thị theo tháng).
              </span>
              <br />
              {revenueGrowthSource === 'custom' && customRangeDayCount !== null && customRangeDayCount < 31
                ? 'Khoảng dưới 31 ngày: gom theo ngày có xác nhận (new_status=1), chỉ Zalo; không bắt đã nhận; không hoàn/hủy (6, 7) — cùng logic với mẫu 7 ngày.'
                : revenueGrowthSource === 'custom' && customRangeDayCount !== null && customRangeDayCount >= 31
                  ? 'Khoảng từ 31 ngày trở lên: mỗi cột là một tháng; đã xác nhận và đã nhận (3), mốc xác nhận trong tháng — chỉ Zalo; không hoàn/hủy.'
                  : revenueGrowthPreset === 'day7'
                    ? '7 ngày: chỉ Zalo; có xác nhận trong ngày (UTC+7 → UTC); không bắt đã nhận; không tính hoàn/hủy (6, 7).'
                    : '6 tháng: cùng cách tính tháng với báo cáo — Zalo, đã nhận (3), mốc xác nhận trong tháng, không hoàn/hủy.'}
            </p>
          </div>
          <div className="revenue-growth-controls">
            <div className="revenue-growth-source-toggle" role="radiogroup" aria-label="Cách xem tăng trưởng">
              <label className="revenue-growth-source-opt">
                <input
                  type="radio"
                  name="revenue-growth-source"
                  checked={revenueGrowthSource === 'preset'}
                  onChange={() => {
                    setRevenueGrowthSource('preset');
                    if (dataLoadedOnce) void fetchRevenueGrowth({ useCustomRange: false });
                  }}
                  disabled={revenueGrowthLoading || !dataLoadedOnce}
                />
                <span>Theo mẫu (7 ngày / 6 tháng)</span>
              </label>
              <label className="revenue-growth-source-opt">
                <input
                  type="radio"
                  name="revenue-growth-source"
                  checked={revenueGrowthSource === 'custom'}
                  onChange={() => {
                    setRevenueGrowthSource('custom');
                    setRevenueGrowthItems([]);
                    setRevenueGrowthTotal(0);
                    setRevenueGrowthError(null);
                  }}
                  disabled={revenueGrowthLoading || !dataLoadedOnce}
                />
                <span>Khoảng tùy chọn</span>
              </label>
            </div>
            {revenueGrowthSource === 'preset' && (
              <label className="revenue-growth-preset-label">
                <span>Kỳ</span>
                <select
                  className="revenue-growth-preset-select"
                  value={revenueGrowthPreset}
                  onChange={(e) => setRevenueGrowthPreset(e.target.value as RevenueGrowthPreset)}
                  disabled={revenueGrowthLoading || !dataLoadedOnce}
                  aria-label="Chọn kỳ tăng trưởng"
                >
                  <option value="day7">7 ngày</option>
                  <option value="month6">6 tháng</option>
                </select>
              </label>
            )}
            {revenueGrowthSource === 'custom' && (
              <div className="revenue-growth-range-block">
                <span className="revenue-growth-range-heading">Khoảng thời gian</span>
                <div className="revenue-growth-range-row">
                  <input
                    type="date"
                    className="revenue-growth-date-input"
                    value={rgFromDay}
                    onChange={(e) => setRgFromDay(e.target.value)}
                    disabled={revenueGrowthLoading || !dataLoadedOnce}
                    aria-label="Từ ngày"
                  />
                  <span className="revenue-growth-range-sep">—</span>
                  <input
                    type="date"
                    className="revenue-growth-date-input"
                    value={rgToDay}
                    onChange={(e) => setRgToDay(e.target.value)}
                    disabled={revenueGrowthLoading || !dataLoadedOnce}
                    aria-label="Đến ngày"
                  />
                  <button
                    type="button"
                    className="revenue-growth-apply-range-btn"
                    onClick={() => void handleApplyCustomRange()}
                    disabled={revenueGrowthLoading || !dataLoadedOnce}
                  >
                    Áp dụng khoảng
                  </button>
                </div>
              </div>
            )}
          </div>
        </div>
        {revenueGrowthError && <div className="dashboard-error revenue-growth-error">❌ {revenueGrowthError}</div>}
        {loading ? (
          <div className="panel-empty">Đang tải dashboard…</div>
        ) : !dataLoadedOnce && !revenueGrowthLoading ? (
          <div className="panel-empty">Chọn tháng và bấm <strong>Tải Dashboard</strong> để tải biểu đồ tăng trưởng.</div>
        ) : revenueGrowthLoading && !revenueGrowthError ? (
          <div className="panel-empty">Đang tải…</div>
        ) : (
          <div className="revenue-growth-table-wrap">
            {revenueGrowthItems.length === 0 && !revenueGrowthError && (
              <p className="revenue-growth-fallback-hint">
                Chưa nhận được mảng cột từ API — đang hiển thị khung thời gian (giờ VN). Nếu số liệu toàn 0, kiểm tra backend và proxy /api.
              </p>
            )}
            <table className="revenue-growth-table">
              <thead>
                <tr>
                  {revenueGrowthDisplayItems.map((it, idx) => (
                    <th
                      key={`rg-h-${revenueGrowthSource === 'custom' ? 'r' : 'p'}-${revenueGrowthPreset}-${rgFromDay}-${rgToDay}-${it.key || idx}-${idx}`}
                    >
                      {it.label || '—'}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                <tr>
                  {revenueGrowthDisplayItems.map((it, idx) => (
                    <td
                      key={`rg-a-${revenueGrowthSource === 'custom' ? 'r' : 'p'}-${revenueGrowthPreset}-${it.key || idx}-${idx}`}
                      className="revenue-growth-amount"
                    >
                      {formatMoney(it.revenue)}
                    </td>
                  ))}
                </tr>
                <tr className="revenue-growth-bars-row">
                  {revenueGrowthDisplayItems.map((it, idx) => {
                    const pct = revenueGrowthMax > 0 ? (it.revenue / revenueGrowthMax) * 100 : 0;
                    return (
                      <td
                        key={`rg-b-${revenueGrowthSource === 'custom' ? 'r' : 'p'}-${revenueGrowthPreset}-${it.key || idx}-${idx}`}
                        className="revenue-growth-bar-cell"
                      >
                        <div className="revenue-growth-bar-track" aria-hidden>
                          <div className="revenue-growth-bar-fill" style={{ height: `${pct}%` }} />
                        </div>
                      </td>
                    );
                  })}
                </tr>
              </tbody>
            </table>
            <div className="revenue-growth-total">
              Tổng kỳ: <strong>{formatMoney(revenueGrowthTotal)}</strong>
            </div>
          </div>
        )}
      </section>

      <div className="dashboard-panels single">
        <section className="dashboard-panel">
          <h3>Top nhân viên theo doanh thu</h3>
          {view.topRevenue.length === 0 ? (
            <div className="panel-empty">Chưa có dữ liệu. Bấm "Tải Dashboard" để xem thống kê.</div>
          ) : (
            <div className="rank-list">
              {view.topRevenue.map((row, idx) => {
                const pct = view.maxRevenue > 0 ? (row.revenue / view.maxRevenue) * 100 : 0;
                return (
                  <button
                    key={`${row.userId}-rev`}
                    className={`rank-item rank-button ${selectedEmployee?.userId === row.userId ? 'active' : ''}`}
                    type="button"
                    onClick={() => handleSelectTopEmployee(row)}
                    title="Xem biểu đồ doanh thu theo ngày trong tháng; bấm cột để xem đơn"
                  >
                    <div className="rank-label">
                      <span className="rank-index">#{idx + 1}</span>
                      <span className="rank-name">{row.fullName || row.userId}</span>
                    </div>
                    <div className="rank-bar-wrap">
                      <div className="rank-bar revenue-bar" style={{ width: `${pct}%` }} />
                    </div>
                    <div className="rank-value">{formatMoney(row.revenue)}</div>
                  </button>
                );
              })}
            </div>
          )}
        </section>
      </div>

      {employeeModalOpen && selectedEmployee && (
        <div
          className="dashboard-modal-overlay"
          role="presentation"
          onMouseDown={(e) => {
            if (e.target === e.currentTarget) closeEmployeeModal();
          }}
        >
          <div
            className="dashboard-modal"
            role="dialog"
            aria-modal="true"
            aria-label="Thống kê nhân viên"
            onMouseDown={(e) => e.stopPropagation()}
          >
            <div className="dashboard-modal-header">
              <div>
                <h3 className="dashboard-modal-title">Thống kê nhân viên theo kỳ báo cáo</h3>
                {dataLoadedOnce && (
                  <p className="dashboard-modal-period">
                    Kỳ: <strong>{formatReportMonthLabel(reportYearMonth)}</strong>
                  </p>
                )}
                <p className="dashboard-modal-employee-name">
                  <strong>{selectedEmployee.fullName || selectedEmployee.userId}</strong>
                </p>
              </div>
              <button type="button" className="dashboard-modal-close-btn" onClick={closeEmployeeModal} aria-label="Đóng">
                Đóng
              </button>
            </div>

            <table className="dashboard-employee-stats-table">
              <thead>
                <tr>
                  <th>Số khách hàng</th>
                  <th>Tổng doanh thu (kỳ)</th>
                </tr>
              </thead>
              <tbody>
                <tr>
                  <td>{selectedEmployee.distinctCustomers}</td>
                  <td>{formatMoney(selectedEmployee.revenue)}</td>
                </tr>
              </tbody>
            </table>

            {employeeChartError && <div className="dashboard-error dashboard-employee-chart-error">❌ {employeeChartError}</div>}
            {employeeChartLoading ? (
              <div className="panel-empty dashboard-employee-chart-loading">Đang tải biểu đồ…</div>
            ) : employeeChartItems.length === 0 ? (
              <div className="panel-empty">Không có dữ liệu cột cho kỳ này.</div>
            ) : (
              <div className="revenue-growth-table-wrap dashboard-employee-revenue-chart">
                <p className="dashboard-employee-chart-caption">Doanh thu theo cột (cùng logic báo cáo — Zalo, xác nhận trong bucket, đã nhận 3)</p>
                <table className="revenue-growth-table employee-revenue-buckets-table">
                  <thead>
                    <tr>
                      {employeeChartItems.map((it, idx) => (
                        <th key={`emp-h-${it.key || idx}-${idx}`} className="employee-bucket-th">
                          <button
                            type="button"
                            className={`employee-bucket-btn ${selectedBucketKey === it.key ? 'active' : ''}`}
                            onClick={() => handleSelectEmployeeBucket(selectedEmployee, it.key)}
                          >
                            {it.label || '—'}
                          </button>
                        </th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    <tr>
                      {employeeChartItems.map((it, idx) => (
                        <td
                          key={`emp-a-${it.key || idx}-${idx}`}
                          className={`revenue-growth-amount ${selectedBucketKey === it.key ? 'employee-bucket-selected' : ''}`}
                        >
                          {formatMoney(it.revenue)}
                        </td>
                      ))}
                    </tr>
                    <tr className="revenue-growth-bars-row">
                      {employeeChartItems.map((it, idx) => {
                        const pct = employeeChartMax > 0 ? (it.revenue / employeeChartMax) * 100 : 0;
                        return (
                          <td
                            key={`emp-b-${it.key || idx}-${idx}`}
                            className={`revenue-growth-bar-cell ${selectedBucketKey === it.key ? 'employee-bucket-selected' : ''}`}
                          >
                            <button
                              type="button"
                              className="employee-bar-hit"
                              onClick={() => handleSelectEmployeeBucket(selectedEmployee, it.key)}
                              aria-label={`Chọn ${it.label}`}
                            >
                              <div className="revenue-growth-bar-track" aria-hidden>
                                <div className="revenue-growth-bar-fill employee-bar-fill" style={{ height: `${pct}%` }} />
                              </div>
                            </button>
                          </td>
                        );
                      })}
                    </tr>
                  </tbody>
                </table>
                <div className="revenue-growth-total">
                  Tổng trên biểu đồ: <strong>{formatMoney(employeeChartTotal)}</strong>
                </div>
              </div>
            )}

            <div className="dashboard-orders-head dashboard-employee-orders-block">
              <h3 className="dashboard-orders-title">
                Đơn hàng theo nhân viên
                {selectedBucketKey ? <span className="dashboard-orders-bucket"> — {selectedBucketLabel}</span> : null}
              </h3>

              {selectedBucketKey && (
                <div className="dashboard-orders-toolbar">
                  <div className="dashboard-order-filter-modes" role="radiogroup" aria-label="Chọn cột lọc">
                    <label className="dashboard-order-filter-radio">
                      <input
                        type="radio"
                        name="dashboardOrderFilterField"
                        checked={orderFilterField === 'orderCode'}
                        onChange={() => setOrderFilterField('orderCode')}
                        disabled={ordersLoading}
                      />
                      <span>Mã đơn</span>
                    </label>
                    <label className="dashboard-order-filter-radio">
                      <input
                        type="radio"
                        name="dashboardOrderFilterField"
                        checked={orderFilterField === 'phone'}
                        onChange={() => setOrderFilterField('phone')}
                        disabled={ordersLoading}
                      />
                      <span>SĐT</span>
                    </label>
                    <label className="dashboard-order-filter-radio">
                      <input
                        type="radio"
                        name="dashboardOrderFilterField"
                        checked={orderFilterField === 'ltReal'}
                        onChange={() => setOrderFilterField('ltReal')}
                        disabled={ordersLoading}
                      />
                      <span>lt_real</span>
                    </label>
                  </div>
                  <input
                    className="dashboard-order-filter-input"
                    type="text"
                    value={orderQuickFilter}
                    onChange={(e) => setOrderQuickFilter(e.target.value)}
                    disabled={ordersLoading}
                    placeholder={orderFilterPlaceholder}
                    aria-label={orderFilterPlaceholder}
                  />
                  <div className="dashboard-orders-count">
                    {ordersLoading ? (
                      <>Đang tải đơn…</>
                    ) : orderQuickFilter.trim() ? (
                      <>
                        Hiển thị <strong>{filteredEmployeeOrders.length}</strong> / Tổng <strong>{employeeOrders.length}</strong> đơn
                      </>
                    ) : (
                      <>
                        Tổng số đơn: <strong>{employeeOrders.length}</strong>
                      </>
                    )}
                  </div>
                </div>
              )}
            </div>

            {!selectedBucketKey ? (
              <div className="panel-empty">Chọn một cột để xem danh sách đơn.</div>
            ) : ordersLoading ? (
              <div className="panel-empty">Đang tải đơn hàng...</div>
            ) : (
              <div className="dashboard-orders-wrap">
                <table className="dashboard-orders-table">
                  <thead>
                    <tr>
                      <th>Mã đơn</th>
                      <th>SĐT</th>
                      <th>Ngày tạo</th>
                      <th>Giá trị đơn hàng</th>
                      <th>lt_real</th>
                      <th>Nhân viên tạo</th>
                    </tr>
                  </thead>
                  <tbody>
                    {employeeOrders.length === 0 ? (
                      <tr>
                        <td colSpan={6} className="orders-empty-cell">
                          Không có đơn trong ô thời gian này.
                        </td>
                      </tr>
                    ) : filteredEmployeeOrders.length === 0 ? (
                      <tr>
                        <td colSpan={6} className="orders-empty-cell">
                          Không có đơn khớp bộ lọc.
                        </td>
                      </tr>
                    ) : (
                      filteredEmployeeOrders.map((order) => (
                        <tr key={`${order.id}-${order.orderCode ?? ''}`}>
                          <td>{order.orderCode || order.id}</td>
                          <td>{order.customerPhone || '-'}</td>
                          <td>{formatInsertedAtVi(order.insertedAt)}</td>
                          <td>{formatMoney(order.totalPrice)}</td>
                          <td>{order.ltReal ?? '-'}</td>
                          <td>{order.creatorName || '-'}</td>
                        </tr>
                      ))
                    )}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
};

export default Dashboard;
