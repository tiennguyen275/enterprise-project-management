---
name: commit
description: Commit, review, push và mở hoặc cập nhật Pull Request cho đồ án. Dùng khi người dùng nói "commit", "push", "tạo PR", "lưu lại".
---

# Quy trình commit và Pull Request

## Danh tính

- Tác giả và người commit là tài khoản git của chủ repo (`git config user.name`, `user.email`). Không đổi cấu hình này, không dùng `--author`.
- Commit và Pull Request không có dòng chữ ký, đồng tác giả hay "Generated with/by".
- `.githooks/commit-msg` và bước kiểm tra trước khi push chặn các dòng này trong commit; `prepare -PrText` chặn trong mô tả PR. Không dùng `--no-verify`.

## Các bước

1. **Phạm vi.** Xem `git status`. Stage từng file theo tên, không dùng `git add -A` hoặc `git add .`. File không chắc thuộc việc này thì để lại và báo.
2. **Nhánh.** Đang ở `dev` hoặc detached HEAD thì tạo `<loại>/<mô-tả-ngắn>`. Không push thẳng lên `dev` hoặc `main`.
3. **Trùng việc.** Chạy `gh pr list` và nhìn PR đang mở; có PR làm cùng việc thì dừng và báo.
4. **Commit.** `<loại>(<phạm vi>): <tóm tắt>`, loại là `feat`, `fix`, `refactor`, `test`, `docs`, `chore`. Tối đa 3 commit, chỉ tách khi là các việc khác nhau.
5. **Mô tả PR.** Viết nháp ra một file ngoài repo theo `.agent/rules/pr-template.md`.
6. **Review.** Chạy skill `code-review` với `-PrText` là file nháp. Sửa mọi lỗi `Critical` và `High`.
7. **Push và PR.** Push nhánh, rồi `gh pr create --base dev --title "<tiêu đề>" --body-file <file>`. Đã có PR thì dùng `gh pr edit`. Không truyền nội dung markdown thẳng vào lệnh shell.
8. **Merge.** Chỉ merge khi người dùng yêu cầu.
9. **Báo cáo.** Nêu nhánh, commit, link PR, kết quả review và test, lỗi `Medium` còn mở, file để lại.
