# Research: Hypergryph multi-channel gacha endpoint evidence

Date: 2026-05-28

## Official endpoint probes

- `https://ak.hypergryph.com/user/headhunting` returned `200` with title `个人中心-明日方舟 | 鹰角网络`.
- `https://ak.hypergryph.com/user/api/inquiry/gacha/cate?uid=1`, `.../history`, and `/user/api/role/info` returned `401`, which proves protected API routes exist at the Arknights CN Account Center origin.
- The current CN Account Center bundle `https://web.hycdn.cn/arknights/user/index.842215.js` contains `x-account-token`, `x-role-token`, `api/inquiry`, `gacha/cate`, and `gacha/history`.
- `https://endfield.hypergryph.com/user/api/inquiry/gacha/cate?uid=1` and `https://endfield.gryphline.com/user/api/inquiry/gacha/cate?uid=1` returned website HTML, not JSON/API errors.
- Endfield official website chunks checked from both Hypergryph CN and Gryphline global sites did not contain `gacha`, `headhunting`, `inquiry`, `role/info`, or equivalent gacha-history API strings.
- `https://www.arknights.global/` returned the public Yostar website. Its checked website bundle did not contain gacha/headhunting/history API strings. The public `/api/resource/game-download-link` endpoint returned download metadata only.

## Conclusion

- Online Account Center sync remains verified only for `arknights_cn`.
- `arknights_global`, `arknights_bilibili`, and `endfield_*` must not reuse the CN Account Center endpoint for online sync.
- The safe implementable scope for non-CN Arknights and Endfield is local gacha-record page support with per-`GameBiz` storage isolation, import/export, deletion, and statistics. Online sync remains hidden/blocked until a separate official endpoint contract is proven.
