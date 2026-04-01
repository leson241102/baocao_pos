const API_BASE_URL = '/api/reports';

let currentData = [];

// Initialize dates
document.addEventListener('DOMContentLoaded', () => {
    const today = new Date();
    const fiveMonthsAgo = new Date();
    fiveMonthsAgo.setMonth(today.getMonth() - 5);
    
    document.getElementById('toDate').value = today.toISOString().split('T')[0];
    document.getElementById('fromDate').value = fiveMonthsAgo.toISOString().split('T')[0];
    
    loadReport();
});

async function loadReport() {
    const fromDate = document.getElementById('fromDate').value;
    const toDate = document.getElementById('toDate').value;
    
    if (!fromDate || !toDate) {
        alert('Vui lòng chọn đầy đủ ngày bắt đầu và kết thúc');
        return;
    }
    
    const loading = document.getElementById('loading');
    const tableContainer = document.getElementById('tableContainer');
    const tbody = document.getElementById('reportBody');
    
    loading.style.display = 'block';
    tableContainer.style.opacity = '0.5';
    
    try {
        const response = await fetch(`${API_BASE_URL}/performance?fromDate=${fromDate}&toDate=${toDate}`);
        if (!response.ok) {
            throw new Error(`HTTP error! status: ${response.status}`);
        }
        
        const result = await response.json();
        currentData = result.data || [];
        
        renderTable(currentData);
    } catch (error) {
        console.error('Error loading report:', error);
        tbody.innerHTML = `<tr><td colspan="30" class="empty-message" style="color: red;">Lỗi: ${error.message}</td></tr>`;
    } finally {
        loading.style.display = 'none';
        tableContainer.style.opacity = '1';
    }
}

function renderTable(data) {
    const tbody = document.getElementById('reportBody');
    
    if (!data || data.length === 0) {
        tbody.innerHTML = '<tr><td colspan="30" class="empty-message">Không có dữ liệu</td></tr>';
        return;
    }
    
    tbody.innerHTML = data.map((item, index) => {
        const completionRate = parseFloat(item.completionRate) || 0;
        const highlightClass = completionRate >= 10 ? 'highlight-orange' : '';
        
        // Format conversion rates - hiển thị 0.0% nếu không có dữ liệu
        const formatConversionRate = (rate) => {
            const value = parseFloat(rate) || 0;
            return value.toFixed(1) + '%';
        };
        
        // Format số liệu - hiển thị '-' nếu = 0 hoặc null
        const formatValue = (val) => {
            if (val === null || val === undefined || val === 0) return '-';
            return val;
        };
        
        // Xác định row highlight (có thể dựa vào tên hoặc điều kiện khác)
        let rowClass = '';
        // Ví dụ: highlight một số nhân viên cụ thể
        // if (item.fullName.includes('Nhung') || item.fullName.includes('Phượng')) {
        //     rowClass = 'highlight-yellow-row';
        // }
        // if (item.fullName.includes('Phương')) {
        //     rowClass = 'highlight-green-row';
        // }
        
        return `
            <tr class="${rowClass}">
                <td class="sticky-col-1">${item.stt}</td>
                <td class="sticky-col-2">${item.fullName}</td>
                <td>${item.totalDataReceived}</td>
                <td>${item.completedOrders}</td>
                <td class="${highlightClass}">${completionRate.toFixed(1)}%</td>
                <td class="conversion-rate-cell">${formatConversionRate(item.conversionRateMonth1)}</td>
                <td class="conversion-rate-cell">${formatConversionRate(item.conversionRateMonth2)}</td>
                <td class="conversion-rate-cell">${formatConversionRate(item.conversionRateMonth3)}</td>
                <td class="conversion-rate-cell">${formatConversionRate(item.conversionRateMonth4)}</td>
                <td>${formatValue(item.month2?.course2)}</td>
                <td>${formatValue(item.month2?.course3)}</td>
                <td>${formatValue(item.month2?.course4)}</td>
                <td class="text-red">${item.month2?.customersNotUpsold || 0}</td>
                <td>${formatValue(item.month3?.course2)}</td>
                <td>${formatValue(item.month3?.course3)}</td>
                <td>${formatValue(item.month3?.course4)}</td>
                <td>${formatValue(item.month3?.course5)}</td>
                <td class="text-red">${item.month3?.customersNotUpsold || 0}</td>
                <td>${formatValue(item.month4?.course2)}</td>
                <td>${formatValue(item.month4?.course3)}</td>
                <td>${formatValue(item.month4?.course4)}</td>
                <td>${formatValue(item.month4?.course5)}</td>
                <td>${formatValue(item.month4?.finalCourse)}</td>
                <td class="text-red">${item.month4?.customersNotUpsold || 0}</td>
                <td>${formatValue(item.month5?.course2)}</td>
                <td>${formatValue(item.month5?.course3)}</td>
                <td>${formatValue(item.month5?.course4)}</td>
                <td>${formatValue(item.month5?.course5)}</td>
                <td>${formatValue(item.month5?.finalCourse)}</td>
                <td class="text-red">${item.month5?.customersNotUpsold || 0}</td>
            </tr>
        `;
    }).join('');
}

function exportToExcel() {
    if (!currentData || currentData.length === 0) {
        alert('Không có dữ liệu để xuất');
        return;
    }
    
    // Simple CSV export
    const headers = [
        'STT', 'Họ Tên', 'Tổng data nhận', 'Số đơn hoàn', 'Tỉ lệ hoàn đơn',
        'Tỉ lệ chuyển đổi tháng 1', 'Tỉ lệ chuyển đổi tháng 2', 'Tỉ lệ chuyển đổi tháng 3', 'Tỉ lệ chuyển đổi tháng 4',
        'Tháng 2 - Liệu trình 2', 'Tháng 2 - Liệu trình 3', 'Tháng 2 - Liệu trình 4', 'Tháng 2 - Số KH chưa upsale',
        'Tháng 3 - Liệu trình 2', 'Tháng 3 - Liệu trình 3', 'Tháng 3 - Liệu trình 4', 'Tháng 3 - Liệu trình 5', 'Tháng 3 - Số KH chưa upsale',
        'Tháng 4 - Liệu trình 2', 'Tháng 4 - Liệu trình 3', 'Tháng 4 - Liệu trình 4', 'Tháng 4 - Liệu trình 5', 'Tháng 4 - Liệu trình cuối', 'Tháng 4 - Số KH chưa upsale',
        'Tháng 5 - Liệu trình 2', 'Tháng 5 - Liệu trình 3', 'Tháng 5 - Liệu trình 4', 'Tháng 5 - Liệu trình 5', 'Tháng 5 - Liệu trình cuối', 'Tháng 5 - Số KH chưa upsale'
    ];
    
    const rows = currentData.map(item => [
        item.stt,
        item.fullName,
        item.totalDataReceived,
        item.completedOrders,
        item.completionRate.toFixed(1) + '%',
        item.conversionRateMonth1.toFixed(1) + '%',
        item.conversionRateMonth2.toFixed(1) + '%',
        item.conversionRateMonth3.toFixed(1) + '%',
        item.conversionRateMonth4.toFixed(1) + '%',
        item.month2?.course2 || 0,
        item.month2?.course3 || 0,
        item.month2?.course4 || 0,
        item.month2?.customersNotUpsold || 0,
        item.month3?.course2 || 0,
        item.month3?.course3 || 0,
        item.month3?.course4 || 0,
        item.month3?.course5 || 0,
        item.month3?.customersNotUpsold || 0,
        item.month4?.course2 || 0,
        item.month4?.course3 || 0,
        item.month4?.course4 || 0,
        item.month4?.course5 || 0,
        item.month4?.finalCourse || 0,
        item.month4?.customersNotUpsold || 0,
        item.month5?.course2 || 0,
        item.month5?.course3 || 0,
        item.month5?.course4 || 0,
        item.month5?.course5 || 0,
        item.month5?.finalCourse || 0,
        item.month5?.customersNotUpsold || 0
    ]);
    
    const csvContent = [
        headers.join(','),
        ...rows.map(row => row.map(cell => `"${cell}"`).join(','))
    ].join('\n');
    
    const blob = new Blob(['\ufeff' + csvContent], { type: 'text/csv;charset=utf-8;' });
    const link = document.createElement('a');
    const url = URL.createObjectURL(blob);
    link.setAttribute('href', url);
    link.setAttribute('download', `bao_cao_hieu_suat_${new Date().toISOString().split('T')[0]}.csv`);
    link.style.visibility = 'hidden';
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
}

