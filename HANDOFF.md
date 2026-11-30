# Cpp2IL — Handoff Context (17/08/2026)

> File này tổng hợp toàn bộ tiến trình + kế hoạch để tiếp tục ở nơi khác.
> Repo chính: `D:\VSCode\Cpp2IL\Cpp2IL` (branch `v39-update`, HEAD = `ad32622`).

---

## 1. MỤC TIÊU HIỆN TẠI (2 TRACK SONG SONG)

| Track | Branch | Dùng cho | Trạng thái |
|---|---|---|---|
| A | `v39-update` (= `main`, cùng commit) | Mọi game KHÔNG phải PvZ Fusion — **Everlusting Life**, **NTRMobile** | Metadata đọc được; **IL bị hỏng nặng** (baseline ISIL rewrite) |
| B | `dev-new-analysis` (tạo từ `new-analysis`, worktree `D:\Temp\opencode\cpp2il-devna`) | **PvZ Fusion** | IL TỐT (11620 expected, 0 stack) — đây là kiến trúc legacy tốt |

- Git từ chối tên branch `dev:new-analysis` (dấu `:` không hợp lệ) → đã dùng **`dev-new-analysis`**.
- Cả `v39-update` và `main` đều ở `ad32622`, đã push. `dev-new-analysis` chưa push.

---

## 2. PHÁT HIỆN QUAN TRỌNG (KẾT LUẬN ĐÃ XÁC NHẬN)

### 2.1. v39-update sinh IL hỏng NGHIÊM TRỌNG — không phải do commit của tôi
- PvZ Fusion trên v39-update: **95223** "Expected X but got Y" + **2086** stack imbalance.
- Baseline này tồn tại NGAY CẢ ở commit `34545f3` (TRƯỚC 12 commit "decompiler improvements" của tôi).
- → ISIL/AsmResolver rewrite (`IlGenerator.cs` + `MetadataResolver.cs`) tự thân sinh IL hỏng. Các commit của tôi không gây regression; chúng chỉ cải thiện mặt **văn bản pattern** (như `_ = expr`, `(nint)0`) chứ KHÔNG sửa IL validity.
- User nhận ra qua dnSpy: bản cũ decompile ra **màu trắng** (IL hợp lệ), bản mới **màu vàng cam** (IL hỏng).

### 2.2. new-analysis (legacy Mono.Cecil + AsmAnalyzerX86) = chất lượng tốt
- PvZ Fusion trên new-analysis: **11620** expected, **0** stack, **0** `(nint)0`, 0 expr. 2432 files, err=0, bad=1535.
- `E:\Tools\net472\Cpp2IL-backup-old` (bản 7/19, Cpp2IL.Core.dll 387072 bytes) cho kết quả TƯƠNG ĐƯƠNG: 11683 expected, 0 stack, 2446 files → xác nhận new-analysis = bản "cũ tốt".
- **Giới hạn new-analysis**: chỉ hỗ trợ metadata v24–31. NTRMobile (metadata **v39**) → "Unsupported metadata version found! We support 24-31, got 39".

### 2.3. Metadata encryption của 2 game
| Game | Metadata magic (8 bytes đầu) | Cơ chế | v39 đọc được? |
|---|---|---|---|
| NTRMobile | `4d5a9000` | Mfuscator cyclic XOR | ✅ (15540/15539 methods) |
| Everlusting Life | `e1b06cfe` | Mfuscator **XXTEA** custom header | ✅ SAU khi rebuild plugin (xem §3.1) |

---

## 3. TRẠNG THÁI CÔNG VIỆC

### 3.1. ✅ Everlusting Life — ĐÃ MỞ ĐƯỢC (phát hiện mới nhất)
- **Vấn đề**: plugin DLL trong `Plugins\Cpp2IL.Plugin.Mfuscator.dll` là bản CŨ (build 22/07) — CHƯA có `CustomMetadataHeaderDecoder` (XXTEA path, thêm trong commit `34545f3`). Source sửa 01/08 nhưng DLL không được build lại → `TryDecodeMetadataHeader` không tồn tại → rơi xuống path cyclic XOR → "Failed to determine header size".
- **Fix**: `git reset --hard HEAD` (dọn working tree lẫn file từ checkout a906067 cũ) → rebuild `Cpp2IL\Cpp2IL.csproj` + `Cpp2IL.Plugin.Mfuscator.csproj` (net10.0) → copy plugin mới vào `Plugins\`.
- **Kết quả**: Everlusting Life chạy thành công — **114120/114123 methods (99.997%)**, ~19 phút.
- **Lệnh chạy** (lưu ý exe-name có khoảng trắng, phải quote):
  ```
  rtk dotnet Cpp2IL\bin\Release\net10.0\Cpp2IL.dll --game-path="D:\SteamLibrary\steamapps\common\Everlusting Life" --exe-name="Everlusting Life" --just-give-me-dlls-asap-dammit
  ```
- **Quality đo được** (decompile bằng ilspycmd 9.1.0.7988):
  - files=6051, err=0, bad=3272, **stack=2473**, **expected=190531**, expr=740, nint0=43365, X0=1908
  - → vẫn rất tệ (giống baseline v39). Đây là mục tiêu cải thiện tiếp.
- Mfuscator Everlusting contract (khớp file thật): HeaderPrefix `[0xE1,0xB0,0x6C,0xFE,0x1F,0x8E,0x7D,0xB9]`, magic `0xFAB11BAF`, version 31, header offset 4, header length 676, key `"fc48e86b730833ef"`, Delta `0x9E3779B9`.

### 3.2. ✅ NTRMobile — chạy được trên v39
- Output hiện tại trong `cpp2il_out` (Assembly-CSharp.dll 2082816 bytes) là **NTRMobile**, KHÔNG phải PvZ.
- 15540/15539 methods. Quality: 270 files, err=0, bad=169, stack=960, expected=21485, expr=153, nint0=3200, X0=301. Đã decompile vào `D:\Temp\opencode\quality_check_ntr`.
- Metadata magic `4d5a9000` (cyclic XOR Mfuscator path).
- new-analysis KHÔNG chạy được NTRMobile (metadata v39).

### 3.3. ✅ PvZ Fusion — v39 đo xong, new-analysis đo xong
- v39: `_ = expr` 250, `(nint)0` 31742, `(string)0` 3721, `(X)0` casts 1259, 29715/29715 methods, IL warnings: 2037 bad files, 2086 stack, 95223 expected.
- new-analysis: 2432 files, err=0, bad=1535, stack=0, expected=11620, expr=0, nint0=0, X0=0.
- backup-old: 2446 files, bad=1548, stack=0, expected=11683.
- Kết luận: **dùng new-analysis (track B) cho PvZ**.

### 3.4. ⏳ Đã push 9 commit (cả v39-update + main, HEAD = `ad32622`)
8b43126 (wire ResolveVirtualCalls + IsThis guards) → c91093e (drop discarded getters + MethodInfo arg Call) → 7fb7ab8 (MethodInfo arg Newobj) → 4c29010 (absolute key-function calls) → 481b74d (HashSet ctor netstandard2.0) → 17af0eb (fields through runtime class handles) → 960d2fc (ldsfld static qua class handles) → ad32622 (resolve all calls + per-method init thunks).
→ LƯU Ý: đây là các commit "cải thiện" TRÊN v39 nhưng KHÔNG sửa được IL validity (xem §2.1).

---

## 4. HẠ TẦNG / BUILD / DEPLOY

### 4.1. Build v39-update
```
rtk dotnet build Cpp2IL\Cpp2IL.csproj -c Release -f net10.0
rtk dotnet build Cpp2IL.Plugin.Mfuscator\Cpp2IL.Plugin.Mfuscator.csproj -c Release -f net10.0
Copy-Item "Cpp2IL.Plugin.Mfuscator\bin\Release\net10.0\Cpp2IL.Plugin.Mfuscator.dll" "D:\VSCode\Cpp2IL\Cpp2IL\Plugins\" -Force
```
⚠️ LUÔN nhớ copy plugin mới vào `Plugins\` sau khi sửa source plugin — đây là bug đã cắn 1 lần (§3.1).

### 4.2. Build new-analysis (track B) — worktree `D:\Temp\opencode\cpp2il-devna`
- `new-analysis` target `net472;net6.0`. Để build dưới .NET 10 cần sửa csproj:
  - `<TargetFrameworks>net472</TargetFrameworks>`
  - `<RuntimeIdentifiers>win-x64</RuntimeIdentifiers>`
  - tắt PublishTrimmed / PublishSingleFile
- ⚠️ CHẠY BẢNG net472 build. Chạy trên .NET 10 runtime → crash "Internal CLR error (0x80131506)" khi patch Cecil.
- net472 build đã thành công trong worktree.

### 4.3. Deploy
- `E:\Tools\net472\Cpp2IL` — hiện chứa build v39 `ad32622` (bản IL hỏng).
- `E:\Tools\net472\Cpp2IL-backup-old` — bản tốt 7/19 (new-analysis quality). CHƯA quyết định deploy lại cái nào.

### 4.4. Push lên GitHub (ruleset AB)
1. Push `v39-update`.
2. Vào GitHub → Settings → Rulesets → rule `19148008` → tạm tắt "Enforcement".
3. `git push origin v39-update:main --force`
4. Bật lại enforcement.
5. Token qua `git credential fill`.

---

## 5. KẾ HOẠCH TIẾP THEO (ưu tiên theo thứ tự)

### 5.1. Track A — cải thiện IL v39 (cho Everlusting + NTRMobile)
- Mục tiêu: giảm `expected`/`stack` warnings. PvZ: 95223 → mục tiêu ~11620 (mức new-analysis). Everlusting: 190531; NTRMobile: 21485.
- Nghi phạm chính trong `Cpp2IL.Core\Analysis\`:
  - `MetadataResolver.cs` — `ResolveVirtualCalls` chèn `Register("rax")` / receiver operand sai.
  - `IlGenerator.cs` — dead-store Pop/Nop handling, stack bookkeeping.
  - So sánh cách ISIL (v39) vs AsmAnalyzerX86 (new-analysis) xử lý cùng pattern — port logic đúng từ new-analysis sang.
- ⚠️ Đo quality bằng **IL validity** (ilspycmd warnings), KHÔNG chỉ đếm pattern text.

### 5.2. Track B — PvZ Fusion trên `dev-new-analysis`
- Worktree đã build net472. Áp dụng fix an toàn (chỉ những gì không phá IL validity).
- Khi ưng: commit + push `dev-new-analysis`.

### 5.3. Đo quality — quy trình chuẩn (ilspycmd)
```
ilspycmd -p -o D:\Temp\opencode\quality_check_XXX <dll>
# rồi python đếm: Incompatible stack, Expected \w+, but got \w+, _ = expr, (nint)0, ((X)0).
```
Script: `D:\Temp\opencode\quality_check.py` (PvZ-specific path); các game khác dùng inline python.
ilspycmd bản đang dùng 9.1.0.7988 (latest 11.0.0.9375 — nên cân nhắc upgrade để đo khớp).

---

## 6. FILE / PATH QUAN TRỌNG

| Path | Ý nghĩa |
|---|---|
| `D:\VSCode\Cpp2IL\Cpp2IL` | Repo v39-update (HEAD `ad32622`, clean sau `git reset --hard`) |
| `D:\VSCode\Cpp2IL\Cpp2IL\cpp2il_out\` | Output gần nhất = **NTRMobile** (2MB DLL) |
| `D:\VSCode\Cpp2IL\Cpp2IL\Cpp2IL.Plugin.Mfuscator\MfuscatorSupportPlugin.cs` | Fixup logic (đang đọc tới ~line 48 khi bị cắt) |
| `...\CustomMetadataHeaderDecoder.cs`, `MfuscatorMetadataContract.cs` | XXTEA decoder + Everlusting contract (lines ~92+) |
| `D:\VSCode\Cpp2IL\Cpp2IL\Cpp2IL.Core\Analysis\MetadataResolver.cs`, `IlGenerator.cs` | Nghi phạm IL hỏng (track A) |
| `D:\Temp\opencode\cpp2il-devna` | Worktree dev-new-analysis (net472 build xong) |
| `D:\Temp\opencode\quality_check_ntr` | NTRMobile decompiled (v39) |
| `D:\Temp\opencode\quality_check_ever` | Everlusting decompiled (v39, 6051 files) |
| `D:\Temp\opencode\quality_check` / `quality_check_newanalysis` / `quality_check_old` | PvZ: v39 / new-analysis / backup-old |
| `E:\Tools\net472\Cpp2IL` (deploy, ad32622) / `E:\Tools\net472\Cpp2IL-backup-old` (bản tốt) | Deploy |

### Game paths
- PvZ Fusion: `D:\PvZ Fusion\BepInEx Game Files` (PlantsVsZombiesRH)
- Everlusting Life: `D:\SteamLibrary\steamapps\common\Everlusting Life` (exe = "Everlusting Life.exe")
- NTRMobile: `E:\H-Games\NTRMobileV0.24` (NTRMobile.exe, GameAssembly.dll ở root)

---

## 7. CẢNH BÁO / LƯU Ý
- **Đừng chạy v39 trên .NET 10 runtime nếu là new-analysis** (crash 0x80131506).
- **Đừng quên copy plugin Mfuscator mới vào `Plugins\`** sau khi build.
- `cpp2il_out` hiện chứa NTRMobile — đừng nhầm với PvZ khi đo.
- Commit "decompiler improvements" trên v39 KHÔNG sửa được IL validity — đừng lặp lại; tập trung vào root cause IL (MetadataResolver/IlGenerator) hoặc port từ new-analysis.
- Nếu checkout commit cũ để bisect: dùng `git checkout <commit> -- <dir>` rồi NHỚ `git reset --hard HEAD` sau đó (đã dính 1 lần, gây build lỗi CS0101/CS0246).
