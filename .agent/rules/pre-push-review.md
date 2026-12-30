---
description: Review bắt buộc theo mức rủi ro trước mọi lần push hoặc merge
globs: "**/*"
---

# Review trước khi push hoặc merge

Khi hoàn thành một tính năng hoặc bản sửa lỗi, tự động làm theo `.agent/skills/commit/SKILL.md` và `.agent/skills/code-review/SKILL.md`; người dùng không cần nhắc.

- `prepare` quyết định mức rủi ro và các vòng cần chạy. Không chạy ít hơn, không ghi vòng chưa chạy. Lượt sửa lỗi theo mục 4 của skill `code-review`.
- `.githooks/pre-push` chặn push khi HEAD chưa có dấu review hợp lệ.
- Không dùng `--no-verify` để bỏ qua hook.
