# Slide_LaTeX — Đồ án tốt nghiệp ART v2

## Biên dịch
Mở `main.tex` bằng XeLaTeX (chạy hai lần) hoặc upload ZIP lên Overleaf, chọn XeLaTeX. Project gồm 24 slide, tỉ lệ 16:9.

## Thư mục
- `slides/`: 24 file TeX; mỗi lệnh `\puttext{x}{y}{width}{size}{color}{text}` chứa một đoạn chữ có thể sửa. Tọa độ và chiều rộng cố định nhằm giữ bố cục gốc; cần chỉnh nếu thay đổi nội dung dài.
- `backgrounds/`: nền PDF giữ hình, logo, khung và đồ họa gốc; không phải TikZ vẽ lại.
- `figures/`: 25 ảnh trích nguyên từ PowerPoint, tên đối tượng gốc trong `index.tsv`. Các ảnh này được cung cấp riêng để tái sử dụng; slide hiện dùng ảnh trong nền PDF.
- `tables/`: 12 bảng LaTeX tabular/booktabs trích từ PowerPoint để tái sử dụng; bảng trên main sử dụng các đoạn chữ định vị.
- `notes/`: lời thuyết trình từng slide.
- `source_text/`: nội dung văn bản trích trực tiếp từ đối tượng PowerPoint để đối chiếu.
- `reference/`: PowerPoint gốc và PDF xuất từ PowerPoint.
- `original_layout.tex`: lựa chọn trình chiếu PDF tham chiếu, không chỉnh chữ trực tiếp.

## Lưu ý
Đây là bản tái dựng từ PPTX, không phải mã nguồn thiết kế gốc. Chữ và số liệu giữ theo nguồn, không hiệu chỉnh nội dung nghiên cứu. Font hoặc ký hiệu toán học có thể khác nhẹ; công thức trên main được tái dựng bằng các đoạn chữ có định vị, chưa chuyển toàn bộ sang cú pháp toán học LaTeX. Khi cần sửa công thức, bảng hoặc ảnh, dùng các file nguồn đối chiếu và chỉnh bố cục tương ứng. PDF đã biên dịch đủ 24 trang bằng XeLaTeX.
