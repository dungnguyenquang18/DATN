# NOC Core Network Anomaly AI - Frontend System

Dự án Frontend xây dựng hệ thống **Giám sát & Dự báo Sự cố Thiết bị Mạng Lõi (Core Network Anomaly Prediction System)** phục vụ trực tiếp cho đội ngũ Kỹ sư NOC.

Hệ thống hoạt động theo chu kỳ suy luận tự động **5 phút/lần**, kết hợp mô hình học sâu **ART (Log Anomaly Pattern)** và mô hình học máy **LightGBM (SNMP Metrics)**.

---

## 🛠 Công nghệ Sử dụng

- **Framework**: [Vue 3](https://vuejs.org/) (Composition API, `<script setup>`)
- **Build Tool**: [Vite](https://vitejs.dev/)
- **Routing**: [Vue Router 4](https://router.vuejs.org/)
- **State Management**: [Pinia](https://pinia.vuejs.org/)
- **Styling**: SCSS (CSS Preprocessor), Hệ thống biến màu sắc tông sáng hiện đại (Light Theme)
- **Kiến trúc**: Base Component Driven Architecture
- **Mock Layer**: Mock API Service mô phỏng đầy đủ dữ liệu thời gian thực và kịch bản thực nghiệm

---

## 🧭 Cấu trúc Dự án

```
d:\Đồ án/
├── src/
│   ├── assets/styles/
│   │   ├── _variables.scss     # Biến SCSS (bảng màu sáng, khoảng cách, font, shadow)
│   │   ├── _mixins.scss        # Mixin tiện ích (flex, truncate, custom scrollbar, responsive)
│   │   ├── _reset.scss         # CSS reset
│   │   └── main.scss           # Global CSS & typography
│   ├── components/
│   │   ├── base/               # BỘ BASE COMPONENT DÙNG CHUNG
│   │   │   ├── BaseButton.vue      # Nút bấm đa biến thể (primary, outline, danger...)
│   │   │   ├── BaseInput.vue       # Ô nhập liệu có label, validation, icon
│   │   │   ├── BaseSelect.vue      # Dropdown lựa chọn
│   │   │   ├── BaseModal.vue       # Hộp thoại popup linh hoạt
│   │   │   ├── BaseCard.vue        # Khối thẻ container
│   │   │   ├── BaseBadge.vue       # Huy hiệu trạng thái
│   │   │   ├── BaseTable.vue       # Bảng dữ liệu có custom slot, loading, empty
│   │   │   ├── BasePagination.vue # Phân trang
│   │   │   ├── BaseAlert.vue       # Banner cảnh báo nguy cấp / thông tin
│   │   │   ├── BaseTabs.vue        # Tab chuyển đổi nội dung
│   │   │   └── BaseStatCard.vue    # Thẻ chỉ số KPI đo lường
│   │   └── common/             # COMPONENT NGHIỆP VỤ MẠNG LÕI
│   │       ├── AppHeader.vue       # Header chứa countdown chu kỳ 5p và profile KS NOC
│   │       ├── AppSidebar.vue      # Menu điều hướng các module giám sát
│   │       ├── CycleTimerBadge.vue # Bộ đếm ngược chu kỳ suy luận 5 phút
│   │       ├── RiskBadge.vue       # Hiển thị mức xác suất sự cố P_combined
│   │       └── LineChart.vue       # Biểu đồ đường xu hướng xác suất & PSI (SVG nhẹ)
│   ├── layouts/
│   │   ├── DefaultLayout.vue   # Layout chuẩn có Header + Sidebar + Content
│   │   └── AuthLayout.vue      # Layout đăng nhập
│   ├── mocks/
│   │   ├── mockData.js         # Dữ liệu mạng lõi (Core Router, Switch, mẫu log, PSI, Models)
│   │   └── mockApi.js          # Service Promise mô phỏng API RESTful
│   ├── router/
│   │   └── index.js            # Khai báo 8 route chính và Auth Navigation Guard
│   ├── stores/
│   │   ├── auth.js             # Quản lý phiên làm việc Kỹ sư NOC
│   │   ├── alerts.js           # Quản lý danh sách cảnh báo và chu kỳ 5p
│   │   └── config.js           # Quản lý chính sách cảnh báo
│   ├── views/                  # MÀN HÌNH TƯƠNG ỨNG 8 USE CASE
│   │   ├── auth/LoginView.vue              # UC01: Đăng nhập Kỹ sư NOC
│   │   ├── dashboard/DashboardView.vue     # UC02: Bảng cảnh báo theo chu kỳ 5 phút
│   │   ├── rca/RcaDetailView.vue           # UC03: Chi tiết nguyên nhân RCA (bảng c_t log)
│   │   ├── history/DeviceHistoryView.vue   # UC04: Tra cứu lịch sử dự báo thiết bị
│   │   ├── quality/DataQualityView.vue     # UC05: Giám sát chất lượng dữ liệu & PSI
│   │   ├── devices/DeviceManagementView.vue# UC06: Quản lý thiết bị mạng
│   │   ├── models/ModelManagementView.vue  # UC07: Quản lý phiên bản mô hình AI
│   │   └── settings/AlertPolicyView.vue    # UC08: Cấu hình chính sách cảnh báo
│   ├── App.vue
│   └── main.js
├── index.html
├── package.json
└── vite.config.js
```

---

## 🚀 Hướng Dẫn Chạy Dự Án

### 1. Khởi động môi trường phát triển (Dev Server):
```bash
npm run dev
```
Trình duyệt sẽ mở tại: `http://localhost:5173/`

### 2. Tài khoản Đăng nhập Demo:
- **Tài khoản**: `noc_engineer`
- **Mật khẩu**: `noc123`
*(Hoặc bất kỳ tài khoản nào để trải nghiệm vai trò Kỹ sư NOC)*

### 3. Đóng gói Production:
```bash
npm run build
```
Thư mục xuất bản: `dist/`
