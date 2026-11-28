---
description: Review nhánh hiện tại so với main bằng subagent code-reviewer
---

1. Chạy `git diff main...HEAD --stat` và `git log main..HEAD --oneline` để biết phạm vi.
2. Tìm mã ticket từ tên nhánh (`ct-xxx-...`) và mở file ticket tương ứng.
3. Gọi subagent `code-reviewer`, đưa cho nó mã ticket và phạm vi diff.
4. Trình bày kết quả theo mức Blocker / Major / Minor, mỗi mục có `file:dòng` và cách sửa. **Không tự sửa** trừ khi người dùng yêu cầu.
