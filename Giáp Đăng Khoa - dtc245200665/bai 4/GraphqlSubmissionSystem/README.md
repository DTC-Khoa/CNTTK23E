# Bai 4 - GraphQL va EduSubmit

## Kich thuoc du an

```text
GraphqlSubmissionSystem/
├─ src/Submission.GraphqlApi/
│  ├─ Program.cs
│  └─ SimpleGraphqlExecutor.cs
├─ src/Submission.GraphqlClient/Program.cs
├─ requests.http
└─ README.md
```

## Thiet ke

1. **Truong cua man hinh**
   - Sinh vien: `id`, `title`, `isOpen`.
   - Giang vien: `id`, `title`, `dueDate`, `maxPoints`, `submissionCount`.
2. **Kieu va quan he**
   - `Assignment` gom cac truong don, mot danh sach `Submission`.
   - `submissionCount` la truong tinh ra tu `Submissions.Count`.
   - `maxPoints` la diem toi da cua tung bai tap.
3. **Diem vao**
   - Chi co mot diem doc `POST /graphql` voi truong `Query.assignments`.
   - Them REST comparison tai `GET /api/assignments`.
4. **Resolver**
   - `id`, `title`, `description`, `isOpen`, `maxPoints`: doc truc tiep tu `Assignment`.
   - `dueDate`: dinh dang `yyyy-MM-dd`.
   - `submissionCount`: dem danh sach `Submissions`.
5. **Loi va gioi han**
   - Truy van rong, sai dang, truong khong ho tro tra 400 va mang `errors`.
   - Ten truong phan biet hoa thuong.
   - Bản tạm hiện chỉ hỗ trợ truy vấn `assignments`, không hỗ trợ argument, mutation hoặc truy vấn lồng.

## Ly do dung Dictionary va JsonElement

- `Dictionary<string, object?>` giu dung cac khoa duoc may khach yeu cau va bo qua truong thua.
- `JsonElement?` cua may khac cho phep doc JSON co hinh dang thay doi tuy tung truy van, khong can tao DTO rieng.

## REST hay GraphQL cho EduSubmit

- Giữ REST cho các thao tác nghiệp vụ cố định như tạo bài tập, nộp bài và đọc một tài nguyên rõ ràng.
- Dùng GraphQL cho màn hình tổng hợp hai hình dạng dữ liệu khác nhau, hạn chế băng thông và lượt đi về.

## Cach chay

Terminal 1:

```powershell
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
```

Terminal 2:

```powershell
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
```

## Kiem tra requests.http

Mo `requests.http`, goi:

1. `GET /`
2-3. Hai truy van hop le.
4. Truong khong ho tro.
5. Truy van rong.
6. Sai hoa thuong.
7. Mau thieu `Content-Type`.
8. REST comparison.

## Ket qua do thuc te

- REST `GET /api/assignments`: 619 byte.
- GraphQL `POST /graphql`: 189 byte voi truy van `id, title, isOpen`.
- GraphQL nho hon khoang 69.5%.

## Bang pha thu

| Thao tac | Du doan | Ket qua that | Giai thich |
|---|---|---|---|
| `assignments { Title }` | 400 | 400, truong `Title` khong ho tro | Ten truong phan biet hoa thuong |
| `assignments { title submissions { status } }` | 400 | 400, truy van can co dang | Ban hoc tap chua ho tro truy van long |
| Truyen than rong | 400 | 400, truy van khong duoc rong | Kiem tra nấc 1 |
| Bo Content-Type | 415 | 415 | ASP.NET Can application/json |
| Go endpoint GET `/graphql` | 405 | 405 | Chi MapPost `/graphql` |
