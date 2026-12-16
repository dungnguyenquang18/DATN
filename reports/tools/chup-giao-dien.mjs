// Chụp lại các ảnh giao diện của báo cáo bằng Playwright.
//
// Cài đặt (chạy một lần, trong thư mục reports/tools):
//   npm init -y
//   npm i playwright
//   npx playwright install chromium
//
// Chạy (PowerShell):
//   $env:ART_ACCOUNT = "tài khoản"; $env:ART_PASSWORD = "mật khẩu"
//   node chup-giao-dien.mjs
//
// Biến môi trường (không ghi tài khoản/mật khẩu vào file):
//   ART_ACCOUNT, ART_PASSWORD   bắt buộc
//   ART_URL      địa chỉ gốc, mặc định https://art.hoangcn.com
//   ART_OUT      thư mục ảnh đầu ra, mặc định ../images
//   ART_ONLY     chỉ chụp một số ảnh, ví dụ "ui_02_dashboard,ui_08_rca"
//   ART_FULL     đặt "1" để chụp thêm bản toàn trang (_full) cho 03, 04, 05, 08
//   ART_HEADED   đặt "1" để xem trình duyệt khi chụp
//
// Ảnh: viewport 1440x900, hệ số 2 => 2880x1800, đúng kích thước ảnh cũ.
// Ảnh cũ được chép sang <thư mục ảnh>/_backup_ui trước khi bị ghi đè.

import { chromium } from 'playwright';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const BASE = (process.env.ART_URL || 'https://art.hoangcn.com').replace(/\/$/, '');
const OUT = path.resolve(process.env.ART_OUT || path.join(here, '..', 'images'));
const ACCOUNT = process.env.ART_ACCOUNT;
const PASSWORD = process.env.ART_PASSWORD;
const ONLY = (process.env.ART_ONLY || '').split(',').map((s) => s.trim()).filter(Boolean);
const FULL = process.env.ART_FULL === '1';

if (!ACCOUNT || !PASSWORD) {
  console.error('Thiếu ART_ACCOUNT hoặc ART_PASSWORD (đặt bằng biến môi trường).');
  process.exit(1);
}

const BACKUP = path.join(OUT, '_backup_ui');
fs.mkdirSync(OUT, { recursive: true });

const want = (name) => ONLY.length === 0 || ONLY.includes(name);

async function save(page, name, { fullPage = false } = {}) {
  const file = path.join(OUT, `${name}.png`);
  if (fs.existsSync(file)) {
    fs.mkdirSync(BACKUP, { recursive: true });
    const dest = path.join(BACKUP, `${name}.png`);
    if (!fs.existsSync(dest)) fs.copyFileSync(file, dest); // chỉ giữ bản gốc đầu tiên
  }
  await page.screenshot({ path: file, fullPage });
  console.log('Đã chụp', path.relative(process.cwd(), file));
}

// Đợi trang tải xong dữ liệu và hết hiệu ứng.
async function settle(page, ms = 800) {
  await page.waitForLoadState('networkidle').catch(() => {});
  await page.waitForTimeout(ms);
}

async function goto(page, route) {
  await page.goto(`${BASE}${route}`, { waitUntil: 'domcontentloaded' });
  await settle(page);
}

const browser = await chromium.launch({ headless: process.env.ART_HEADED !== '1' });
const context = await browser.newContext({
  viewport: { width: 1440, height: 900 },
  deviceScaleFactor: 2,
  locale: 'vi-VN',
  timezoneId: 'Asia/Ho_Chi_Minh',
});
const page = await context.newPage();

try {
  // 1. Màn đăng nhập. Bản triển khai hiện chuyển /login sang /dashboard khi chưa có phiên
  //    (GET /api/users/me trả 302 và FE coi là đã đăng nhập), nên giả lập 401 để hiện form.
  if (want('ui_01_login')) {
    const loginCtx = await browser.newContext({
      viewport: { width: 1440, height: 900 },
      deviceScaleFactor: 2,
      locale: 'vi-VN',
      timezoneId: 'Asia/Ho_Chi_Minh',
    });
    const loginPage = await loginCtx.newPage();
    await loginPage.route('**/api/users/me', (r) =>
      r.fulfill({ status: 401, contentType: 'application/json', body: '{}' }));
    await goto(loginPage, '/login');
    await save(loginPage, 'ui_01_login');
    await loginCtx.close();
  }

  // Đăng nhập bằng API để lấy cookie phiên (giống thao tác đăng nhập trên giao diện)
  const res = await context.request.post(`${BASE}/api/users/sign-in`, {
    data: { account: ACCOUNT, password: PASSWORD },
  });
  if (!res.ok()) throw new Error(`Đăng nhập thất bại: HTTP ${res.status()}`);
  await goto(page, '/dashboard');
  await page.waitForURL('**/dashboard', { timeout: 30000 });
  await settle(page, 1500);

  // 2. Trạng thái và cảnh báo
  if (want('ui_02_dashboard')) await save(page, 'ui_02_dashboard');

  // 8. Chi tiết cảnh báo: mở dòng cảnh báo đầu tiên trên dashboard
  if (want('ui_08_rca') || (FULL && want('ui_08_rca_full'))) {
    const btn = page.getByRole('button', { name: 'Chi tiết nguyên nhân' }).first();
    if (await btn.count()) {
      await btn.click();
      await page.waitForURL('**/rca/**', { timeout: 30000 });
      await settle(page, 1500);
      if (want('ui_08_rca')) await save(page, 'ui_08_rca');
      if (FULL && want('ui_08_rca_full')) await save(page, 'ui_08_rca_full', { fullPage: true });
    } else {
      console.warn('Không có cảnh báo nào ở chu kỳ hiện tại, bỏ qua ui_08_rca. Chọn chu kỳ có cảnh báo rồi chạy lại với ART_ONLY=ui_08_rca.');
    }
  }

  // Các màn còn lại: [tên ảnh, đường dẫn, có bản toàn trang]
  const screens = [
    ['ui_03_history', '/history', true],
    ['ui_04_quality', '/quality', true],
    ['ui_05_devices', '/devices', true],
    ['ui_06_models', '/models', false],
    ['ui_07_policy', '/settings', false],
  ];
  for (const [name, route, hasFull] of screens) {
    if (!want(name) && !(FULL && hasFull && want(`${name}_full`))) continue;
    await goto(page, route);
    await settle(page, 1200);
    if (want(name)) await save(page, name);
    if (FULL && hasFull && want(`${name}_full`)) await save(page, `${name}_full`, { fullPage: true });
  }
} finally {
  await browser.close();
}
