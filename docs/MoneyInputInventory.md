# Kiểm kê ô nhập tiền

Tất cả ô nhập tiền dùng `MoneyTextBox`. `Value` là `decimal` two-way; chuỗi có dấu chấm chỉ tồn tại ở ô nhập. `MoneyTextBoxBehavior` được dùng cho các ô lọc vốn có binding chuỗi và không lưu xuống cơ sở dữ liệu.

| Màn hình/chức năng | XAML | Tên ô | Binding/property | Trạng thái |
|---|---|---|---|---|
| Bán hàng | `Views/MainWindow.axaml` | ô giá bán nhanh | `GiaBanDangNhapValue` | `MoneyTextBox` |
| Bán hàng | `Views/MainWindow.axaml` | giảm giá | `SaleDiscountInput` | `MoneyTextBox` |
| Bán hàng | `Views/MainWindow.axaml` | tiền khách đưa | `TienKhachDua` | `MoneyTextBox` |
| Bán hàng | `Views/MainWindow.axaml` | giá bán inline | `GiaBanDangNhapValue` | `MoneyTextBox` |
| Nhập hàng | `Views/MainWindow.axaml` | giá nhập inline | `DonGiaNhap` | `MoneyTextBox` |
| Nhập hàng | `Views/MainWindow.axaml` | chi phí khác | `PhieuNhapChiPhiKhac` | `MoneyTextBox` |
| Nhập hàng | `Views/MainWindow.axaml` | đã thanh toán | `PhieuNhapDaThanhToan` | `MoneyTextBox` |
| Sổ quỹ | `Views/MainWindow.axaml` | số tiền phiếu thu/chi | `SoQuyPhieuSoTien` | `MoneyTextBox` |
| Lọc sổ quỹ | `Views/MainWindow.axaml` | từ/đến số tiền | `SoQuyLocTienTuText`, `SoQuyLocTienDenText` | `MoneyTextBoxBehavior` |
| Lọc hóa đơn | `Views/MainWindow.axaml` | từ/đến tiền | `InvoiceFilterMinTotal`, `InvoiceFilterMaxTotal` | `MoneyTextBoxBehavior` |
| Sửa hóa đơn | `Views/HoaDonEditorWindow.axaml` | đơn giá, giảm giá | `DonGia`, `GiamGia` | `MoneyTextBox` |
| Sửa phiếu nhập | `Views/PhieuNhapEditorWindow.axaml` | giá nhập, giảm giá | `DonGiaNhap`, `GiamGia` | `MoneyTextBox` |
| Sửa phiếu nhập | `Views/PhieuNhapEditorWindow.axaml` | chi phí, giảm giá, đã thanh toán | `NumChiPhiKhac`, `NumGiamGia`, `NumDaThanhToan` | `MoneyTextBox` |
| Sản phẩm | `Views/ProductEditorWindow.axaml` | giá bán, giá vốn | code-behind `ProductOption.GiaBan`, `ProductOption.GiaVon` | `MoneyTextBox` |
| Nhập giá bán | `Views/NhapGiaBanWindow.axaml` | giá bán | code-behind `GiaBanTextBox` | `MoneyTextBox` |
| Thu nợ hóa đơn | `Views/ThuNoHoaDonWindow.axaml` | tiền thu | code-behind `TienThuBox` | `MoneyTextBox` |
| Thu nợ khách hàng | `Views/ThuNoKhachHangWindow.axaml` | số tiền thu | code-behind `TxtSoTienThu` | `MoneyTextBox` |
| Thanh toán nhà cung cấp | `Views/ThanhToanCongNoNhaCungCapWindow.axaml` | số tiền thanh toán | code-behind `TxtSoTienThanhToan` | `MoneyTextBox` |
| Thanh toán phiếu nhập | `Views/ThanhToanPhieuNhapWindow.axaml` | tiền thanh toán | code-behind `TienThanhToanBox` | `MoneyTextBox` |

Các giá trị tổng tiền, tiền thừa, công nợ, VAT/chiết khấu đã tính và các báo cáo là `TextBlock`/property hiển thị, không phải ô nhập nên không gắn behavior. Không có `TextBox` nhập tiền nào khác sau khi rà soát toàn bộ XAML; các `TextBox` số lượng trong sản phẩm và giỏ hàng dùng `NumericTextEdit` riêng theo đúng nghiệp vụ số lượng.
