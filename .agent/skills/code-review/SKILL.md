---
name: code-review
description: Review thay đổi trước khi push theo mức rủi ro (Docs, Standard, Risk), gồm cổng tự động, các vòng review độc lập, sửa lỗi và đóng dấu cho HEAD.
---

# Quy trình review

Chạy sau khi đã commit, trước `git push`. Chạy lệnh từ thư mục gốc của checkout hoặc worktree đang làm.

## 1. Mức rủi ro

`tools/ReviewTier.ps1` quyết định theo tên file:

| Mức | Khi nào | Vòng bắt buộc |
| :--- | :--- | :--- |
| Docs | Chỉ có file `.md` | R1, R2 |
| Standard | Còn lại | R1, R2 |
| Risk | Đăng nhập, phân quyền, người dùng, xóa, file đính kèm, entity và database, cấu hình, Docker, script kiểm tra | R1, R2, Confirm, code-review |

Tên file không lộ rủi ro thì thêm `-Risk "<lý do>"` khi `prepare`. Khai báo này giữ nguyên cho cả nhánh ở các lần `prepare` sau.

## 2. Chuẩn bị

```powershell
pwsh -NoProfile -File tools/Invoke-PrePushReview.ps1 -Action prepare -PrText <file mô tả PR>
```

Lệnh chạy cổng tự động (build, test, lint, comment, vệ sinh repo), kiểm tra danh tính commit và sinh một file dispatch cho mỗi vòng. `-PrText` là tùy chọn; có nó thì R2 đối chiếu mô tả PR với code.

## 3. Các vòng review

1. Chạy R1 và R2 song song, mỗi vòng là một reviewer độc lập chỉ nhận file dispatch của mình.
2. Ở mức Risk, chạy tiếp Confirm và code-review sau khi R1, R2 xong; không đưa kết quả của R1, R2 cho hai vòng này.
3. Vòng trả kết quả rỗng hoặc thiếu file trong `Coverage` thì chạy lại một lần. Vẫn lỗi thì dừng và báo. Không ghi một vòng chưa chạy.

## 4. Sửa lỗi

1. **Kiểm chứng trước.** Code chứng minh lỗi không đúng thì không sửa, ghi lại lý do kèm `file:dòng`.
2. **Sửa nguyên nhân gốc** ở mọi vị trí được nêu, không sửa thêm việc khác.
3. **Kiểm tra ảnh hưởng:** tìm mọi nơi gọi khi đổi chữ ký hàm, giá trị trả về, giá trị mặc định.
4. Build và test lại, commit, rồi chạy lại `prepare` (kèm `-PrText`), R1 và R2 cho HEAD mới. Confirm và code-review chạy một lần cho mỗi nhánh ở lượt đầu và được tính cho các lượt sửa sau; chạy lại chúng khi bản sửa thêm phần Risk mới.
5. Tối đa 5 lượt. Còn lỗi thì dừng và báo người dùng.

## 5. Đóng dấu

Ghi các lỗi còn mở vào file `openFindings` mà `prepare` in ra (`[]` khi không còn), dạng `[{"severity":"Medium","title":"...","file":"..."}]`, rồi chạy:

```powershell
pwsh -NoProfile -File tools/Invoke-PrePushReview.ps1 -Action stamp -Rounds "R1,R2"
pwsh -NoProfile -File tools/Invoke-PrePushReview.ps1 -Action stamp -Rounds "R1,R2,Confirm,code-review"
```

Dùng lệnh thứ hai cho mức Risk. Chỉ ghi vòng đã chạy theo mục 4. Script từ chối khi thiếu vòng, còn lỗi `Critical` hoặc `High`, `prepare` chưa chạy cho HEAD hiện tại, còn thay đổi chưa commit, còn file mới chưa `git add` trong `backend/`, `frontend/`, `tools/`, `.githooks/`, hoặc cổng tự động hỏng. Lỗi `Medium` còn mở phải nêu trong mô tả PR.
