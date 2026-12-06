#!/usr/bin/env python3
"""
Skland API minimal probe for Starward planning.

Purpose:
- Verify whether generate_cred_by_code should use api/v1 or web/v1.
- Verify which signed-header profile can call binding/player info.
- Print only redacted diagnostics; never print token/cred/sign/cookie/raw player data.

Usage:
    python skland_probe.py

Optional:
    pip install qrcode[pil]
    # If installed, this script prints an ASCII QR code in the terminal.

Security notes:
- Credentials are kept in memory only.
- No files are written.
- The script intentionally does not persist reports, QR images, tokens, or responses.
"""

from __future__ import annotations

import argparse
import base64
import copy
import gzip
import hashlib
import hmac
import json
import sys
import time
import zlib
import urllib.error
import urllib.parse
import urllib.request
from dataclasses import dataclass
from typing import Any, Callable

SKLAND_APP_CODE = "4ca99fa6b56cc2ba"
AS_ORIGIN = "https://as.hypergryph.com"
ZONAI_ORIGIN = "https://zonai.skland.com"

API_GENERATE_CRED_URL = f"{ZONAI_ORIGIN}/api/v1/user/auth/generate_cred_by_code"
WEB_GENERATE_CRED_URL = f"{ZONAI_ORIGIN}/web/v1/user/auth/generate_cred_by_code"
BINDING_URL = f"{ZONAI_ORIGIN}/api/v1/game/player/binding"
PLAYER_INFO_URL = f"{ZONAI_ORIGIN}/api/v1/game/player/info"
GAME_CARDS_URL = f"{ZONAI_ORIGIN}/api/v1/game/cards"

HTTP_TIMEOUT = 25
SCAN_POLL_SECONDS = 2
SCAN_MAX_ATTEMPTS = 60

ANDROID_USER_AGENT = "Skland/1.32.1 (com.hypergryph.skland; build:103201004; Android 33; ) Okhttp/4.11.0"
IOS_USER_AGENT = "Skland/1.21.0 (com.hypergryph.skland; build:102100065; iOS 17.6.0; ) Alamofire/5.7.1"
WEB_USER_AGENT = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/129.0.0.0 Safari/537.36"


class ProbeError(RuntimeError):
    pass


@dataclass(frozen=True)
class HttpResult:
    status: int
    data: Any
    headers: dict[str, str]


@dataclass(frozen=True)
class CredBundle:
    endpoint_name: str
    cred: str
    token: str
    user_id: str | None


@dataclass(frozen=True)
class HeaderProfile:
    name: str
    user_agent: str
    platform: str
    did: str
    v_name: str
    extra_headers: dict[str, str]
    compact_json: bool


def log(message: str = "") -> None:
    print(message, flush=True)


def redact(value: Any, keep: int = 3) -> str:
    text = "" if value is None else str(value)
    if not text:
        return "<empty>"
    if len(text) <= keep * 2:
        return "*" * len(text)
    return f"{text[:keep]}***{text[-keep:]}"


def redacted_uid(value: Any) -> str:
    text = "" if value is None else str(value)
    if len(text) <= 4:
        return redact(text, keep=1)
    return f"{text[:2]}***{text[-2:]}"


def summarize_json(value: Any) -> str:
    if isinstance(value, dict):
        keys = ", ".join(sorted(str(k) for k in value.keys())[:12])
        return f"dict keys=[{keys}]"
    if isinstance(value, list):
        return f"list len={len(value)}"
    return type(value).__name__


def summarize_structure(value: Any, *, depth: int = 0, max_depth: int = 5) -> Any:
    if depth >= max_depth:
        return type(value).__name__
    if isinstance(value, dict):
        keys = sorted(str(k) for k in value.keys())
        if len(keys) > 40:
            sample_keys = keys[:20]
            return {"_type": "dict", "_len": len(keys), "_sampleKeys": sample_keys}
        return {str(k): summarize_structure(v, depth=depth + 1, max_depth=max_depth) for k, v in value.items()}
    if isinstance(value, list):
        if not value:
            return {"_type": "list", "_len": 0}
        return {"_type": "list", "_len": len(value), "_sample": summarize_structure(value[0], depth=depth + 1, max_depth=max_depth)}
    if value is None:
        return "null"
    if isinstance(value, bool):
        return "bool"
    if isinstance(value, int):
        return "int"
    if isinstance(value, float):
        return "float"
    return type(value).__name__


def log_structure(label: str, data: Any) -> None:
    log(f"\n== Sanitized structure: {label} ==")
    log(json.dumps(summarize_structure(data), ensure_ascii=False, indent=2))


def log_interesting_keys(label: str, data: Any) -> None:
    if not isinstance(data, dict):
        return
    candidates = [
        "activity", "activityInfoMap", "sideStory", "sidestory", "storyReview", "actArchive",
        "rogue", "rogueInfoMap", "sandbox", "crisis", "rune", "trial", "trials", "navigator",
        "tower", "campaign", "routine", "building", "manufactureFormulaInfoMap",
    ]
    found = [key for key in candidates if key in data]
    log(f"[structure:{label}] topKeys={sorted(str(k) for k in data.keys())}")
    log(f"[structure:{label}] interestingKeys={found}")


def json_dumps_for_body(payload: dict[str, Any]) -> str:
    # Compact JSON keeps signing and sent body deterministic.
    return json.dumps(payload, ensure_ascii=False, separators=(",", ":"))


def decode_response_body(raw: bytes, headers: dict[str, str]) -> bytes:
    if not raw:
        return raw
    encoding = ""
    for key, value in headers.items():
        if key.lower() == "content-encoding":
            encoding = value.lower()
            break
    try:
        if "gzip" in encoding or raw.startswith(b"\x1f\x8b"):
            return gzip.decompress(raw)
        if "deflate" in encoding:
            return zlib.decompress(raw)
    except OSError:
        # Fall through to raw preview; keep failure visible without leaking sensitive values.
        return raw
    return raw


def parse_json_response(raw: bytes, headers: dict[str, str]) -> Any:
    raw = decode_response_body(raw, headers)
    if not raw:
        return None
    try:
        return json.loads(raw.decode("utf-8"))
    except UnicodeDecodeError:
        return {"_nonJsonPreviewBase64": base64.b64encode(raw[:120]).decode("ascii")}
    except json.JSONDecodeError:
        return {"_nonJsonPreview": raw[:200].decode("utf-8", errors="replace")}


def request_json(
    method: str,
    url: str,
    *,
    payload: dict[str, Any] | None = None,
    headers: dict[str, str] | None = None,
    timeout: int = HTTP_TIMEOUT,
) -> HttpResult:
    method = method.upper()
    request_headers = dict(headers or {})
    body: bytes | None = None
    if payload is not None:
        body_text = json_dumps_for_body(payload)
        body = body_text.encode("utf-8")
        request_headers.setdefault("Content-Type", "application/json")
    request_headers.setdefault("Accept", "application/json")

    req = urllib.request.Request(url, data=body, headers=request_headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            raw = resp.read()
            response_headers = dict(resp.headers.items())
            return HttpResult(resp.status, parse_json_response(raw, response_headers), response_headers)
    except urllib.error.HTTPError as exc:
        raw = exc.read()
        response_headers = dict(exc.headers.items())
        return HttpResult(exc.code, parse_json_response(raw, response_headers), response_headers)
    except urllib.error.URLError as exc:
        raise ProbeError(f"Network error for {method} {safe_url(url)}: {exc.reason}") from exc


def safe_url(url: str) -> str:
    parsed = urllib.parse.urlsplit(url)
    if not parsed.query:
        return url
    query = urllib.parse.parse_qsl(parsed.query, keep_blank_values=True)
    redacted_query = []
    for key, value in query:
        if key.lower() in {"uid", "scanid", "scancode", "token", "code"}:
            redacted_query.append((key, redact(value)))
        else:
            redacted_query.append((key, value))
    return urllib.parse.urlunsplit(
        (parsed.scheme, parsed.netloc, parsed.path, urllib.parse.urlencode(redacted_query), parsed.fragment)
    )


def api_status(data: Any) -> tuple[Any, Any]:
    if not isinstance(data, dict):
        return None, None
    code = data.get("code", data.get("status"))
    message = data.get("message", data.get("msg"))
    return code, message


def has_ok_status(data: Any) -> bool:
    code, _ = api_status(data)
    return code == 0


def get_data(data: Any) -> Any:
    if isinstance(data, dict):
        return data.get("data")
    return None


def require_ok(result: HttpResult, label: str) -> Any:
    code, message = api_status(result.data)
    log(f"[{label}] HTTP {result.status}, apiCode={code}, message={message!r}, body={summarize_json(result.data)}")
    if result.status < 200 or result.status >= 300:
        raise ProbeError(f"{label} returned HTTP {result.status}.")
    if not has_ok_status(result.data):
        raise ProbeError(f"{label} returned apiCode={code}, message={message!r}.")
    return get_data(result.data)


def create_scan() -> str:
    result = request_json(
        "POST",
        f"{AS_ORIGIN}/general/v1/gen_scan/login",
        payload={"appCode": SKLAND_APP_CODE},
        headers={"Content-Type": "application/json"},
    )
    data = require_ok(result, "gen_scan/login")
    scan_id = data.get("scanId") if isinstance(data, dict) else None
    if not scan_id:
        raise ProbeError("gen_scan/login response missing data.scanId.")
    return str(scan_id)


def print_qr_or_url(scan_url: str) -> None:
    log("\n请使用森空岛 App 扫描下面的登录二维码/URL。不要把这个 URL 发给别人。")
    try:
        import qrcode  # type: ignore

        qr = qrcode.QRCode(border=1)
        qr.add_data(scan_url)
        qr.make(fit=True)
        qr.print_ascii(invert=True)
    except Exception:
        log("未检测到 qrcode 包，无法打印终端二维码。可运行：pip install qrcode[pil]")
    log(f"扫码 URL: {scan_url}")


def poll_scan_code(scan_id: str) -> str:
    query = urllib.parse.urlencode({"scanId": scan_id})
    url = f"{AS_ORIGIN}/general/v1/scan_status?{query}"
    log(f"\n开始轮询扫码状态，最多 {SCAN_MAX_ATTEMPTS * SCAN_POLL_SECONDS} 秒...")
    for attempt in range(1, SCAN_MAX_ATTEMPTS + 1):
        time.sleep(SCAN_POLL_SECONDS)
        result = request_json("GET", url)
        if result.status < 200 or result.status >= 300:
            log(f"[scan_status] attempt={attempt}, HTTP {result.status}")
            continue
        if has_ok_status(result.data):
            data = get_data(result.data)
            scan_code = data.get("scanCode") if isinstance(data, dict) else None
            if scan_code:
                log(f"[scan_status] 已扫码，scanCode={redact(scan_code)}")
                return str(scan_code)
        if attempt % 5 == 0:
            code, message = api_status(result.data)
            log(f"[scan_status] waiting... attempt={attempt}, apiCode={code}, message={message!r}")
    raise ProbeError("扫码超时。")


def get_oauth_token_by_scan_code(scan_code: str) -> str:
    result = request_json(
        "POST",
        f"{AS_ORIGIN}/user/auth/v1/token_by_scan_code",
        payload={"scanCode": scan_code},
        headers={"Content-Type": "application/json"},
    )
    data = require_ok(result, "token_by_scan_code")
    token = data.get("token") if isinstance(data, dict) else None
    if not token:
        raise ProbeError("token_by_scan_code response missing data.token.")
    log(f"[token_by_scan_code] token={redact(token)}")
    return str(token)


def get_grant_code(oauth_token: str) -> str:
    result = request_json(
        "POST",
        f"{AS_ORIGIN}/user/oauth2/v2/grant",
        payload={"appCode": SKLAND_APP_CODE, "token": oauth_token, "type": 0},
        headers={"User-Agent": IOS_USER_AGENT, "Content-Type": "application/json"},
    )
    data = require_ok(result, "oauth2/v2/grant")
    code = data.get("code") if isinstance(data, dict) else None
    if not code:
        raise ProbeError("oauth2/v2/grant response missing data.code.")
    log(f"[oauth2/v2/grant] code={redact(code)}")
    return str(code)


def generate_cred(endpoint_name: str, url: str, grant_code: str, headers: dict[str, str]) -> tuple[bool, CredBundle | None, HttpResult]:
    safe_headers = copy.deepcopy(headers)
    safe_headers.setdefault("Content-Type", "application/json")
    result = request_json(
        "POST",
        url,
        payload={"code": grant_code, "kind": 1},
        headers=safe_headers,
    )
    code, message = api_status(result.data)
    data = get_data(result.data)
    has_cred = isinstance(data, dict) and bool(data.get("cred"))
    has_token = isinstance(data, dict) and bool(data.get("token"))
    log(
        f"[generate_cred:{endpoint_name}] HTTP {result.status}, "
        f"apiCode={code}, message={message!r}, hasCred={has_cred}, hasToken={has_token}"
    )
    if result.status >= 200 and result.status < 300 and has_ok_status(result.data) and has_cred and has_token:
        bundle = CredBundle(
            endpoint_name=endpoint_name,
            cred=str(data["cred"]),
            token=str(data["token"]),
            user_id=str(data.get("userId")) if data.get("userId") is not None else None,
        )
        log(
            f"[generate_cred:{endpoint_name}] selected candidate cred={redact(bundle.cred)}, "
            f"token={redact(bundle.token)}, userId={redact(bundle.user_id)}"
        )
        return True, bundle, result
    return False, None, result


def header_profiles() -> list[HeaderProfile]:
    return [
        HeaderProfile(
            name="A Android empty platform/dId/vName compact-json",
            user_agent=ANDROID_USER_AGENT,
            platform="",
            did="",
            v_name="",
            extra_headers={"Accept-Encoding": "gzip", "Connection": "close"},
            compact_json=True,
        ),
        HeaderProfile(
            name="B iOS platform=1 dId='' vName=1.21.0 default-json",
            user_agent=IOS_USER_AGENT,
            platform="1",
            did="",
            v_name="1.21.0",
            extra_headers={
                "Accept-Encoding": "gzip",
                "Content-Type": "application/json",
                "Accept-Language": "zh-Hans-CN;q=1.0",
                "language": "zh-hans-CN",
            },
            compact_json=False,
        ),
    ]


def web_cred_headers() -> dict[str, str]:
    # This is used only for web/v1 generate_cred_by_code testing, not for signed game APIs.
    return {
        "User-Agent": WEB_USER_AGENT,
        "Content-Type": "application/json",
        "Referer": "https://www.skland.com/",
        "Origin": "https://www.skland.com",
        "dId": "",
        "platform": "3",
        "timestamp": str(int(time.time())),
        "vName": "1.0.0",
    }


def app_cred_headers() -> dict[str, str]:
    return {
        "User-Agent": ANDROID_USER_AGENT,
        "Accept-Encoding": "gzip",
        "Connection": "close",
        "Content-Type": "application/json",
    }


def json_header_for_sign(profile: HeaderProfile, timestamp: int) -> tuple[dict[str, str], str]:
    header_for_sign = {
        "platform": profile.platform,
        "timestamp": str(timestamp),
        "dId": profile.did,
        "vName": profile.v_name,
    }
    if profile.compact_json:
        header_json = json.dumps(header_for_sign, ensure_ascii=False, separators=(",", ":"))
    else:
        # Mirrors JavaScript JSON.stringify insertion order with default separators.
        header_json = json.dumps(header_for_sign, ensure_ascii=False, separators=(",", ":"))
    return header_for_sign, header_json


def sign_request(cred_token: str, url: str, query_or_body: str, profile: HeaderProfile) -> dict[str, str]:
    parsed = urllib.parse.urlsplit(url)
    timestamp = int(time.time())
    header_for_sign, header_json = json_header_for_sign(profile, timestamp)
    secret = f"{parsed.path}{query_or_body}{timestamp}{header_json}"
    hex_secret = hmac.new(cred_token.encode("utf-8"), secret.encode("utf-8"), hashlib.sha256).hexdigest()
    signature = hashlib.md5(hex_secret.encode("utf-8")).hexdigest()
    headers = {
        "User-Agent": profile.user_agent,
        **profile.extra_headers,
        **header_for_sign,
        "sign": signature,
    }
    return headers


def signed_get(bundle: CredBundle, url: str, query: str, profile: HeaderProfile) -> HttpResult:
    final_url = f"{url}?{query}" if query else url
    headers = sign_request(bundle.token, final_url, query, profile)
    headers["cred"] = bundle.cred
    return request_json("GET", final_url, headers=headers)


def test_binding(bundle: CredBundle, profile: HeaderProfile) -> tuple[bool, Any]:
    result = signed_get(bundle, BINDING_URL, "", profile)
    code, message = api_status(result.data)
    data = get_data(result.data)
    app_count = len(data.get("list", [])) if isinstance(data, dict) and isinstance(data.get("list"), list) else None
    log(
        f"[binding:{bundle.endpoint_name}:{profile.name}] HTTP {result.status}, "
        f"apiCode={code}, message={message!r}, appCount={app_count}"
    )
    return result.status >= 200 and result.status < 300 and has_ok_status(result.data), data


def pick_arknights_uid(binding_data: Any) -> str | None:
    if not isinstance(binding_data, dict):
        return None
    for app in binding_data.get("list", []) or []:
        if not isinstance(app, dict):
            continue
        if app.get("appCode") != "arknights":
            continue
        default_uid = app.get("defaultUid")
        if default_uid:
            return str(default_uid)
        binding_list = app.get("bindingList") or app.get("binding_list") or []
        if binding_list and isinstance(binding_list[0], dict) and binding_list[0].get("uid"):
            return str(binding_list[0]["uid"])
    return None


def test_game_cards(bundle: CredBundle, profile: HeaderProfile, *, structure: bool = False) -> bool:
    result = signed_get(bundle, GAME_CARDS_URL, "", profile)
    code, message = api_status(result.data)
    data = get_data(result.data)
    cards = data.get("list") if isinstance(data, dict) else None
    log(
        f"[game_cards:{bundle.endpoint_name}:{profile.name}] HTTP {result.status}, "
        f"apiCode={code}, message={message!r}, cards={len(cards) if isinstance(cards, list) else None}"
    )
    if structure and result.status >= 200 and result.status < 300 and has_ok_status(result.data):
        log_interesting_keys("game_cards", data)
        log_structure("game_cards.data", data)
    return result.status >= 200 and result.status < 300 and has_ok_status(result.data)


def test_player_info(bundle: CredBundle, profile: HeaderProfile, uid: str, *, structure: bool = False) -> bool:
    query = urllib.parse.urlencode({"uid": uid})
    result = signed_get(bundle, PLAYER_INFO_URL, query, profile)
    code, message = api_status(result.data)
    data = get_data(result.data)
    status = data.get("status") if isinstance(data, dict) else None
    chars = data.get("chars") if isinstance(data, dict) else None
    char_map = data.get("charInfoMap") if isinstance(data, dict) else None
    equip_map = data.get("equipmentInfoMap") if isinstance(data, dict) else None
    first_char_keys: list[str] = []
    if isinstance(chars, list) and chars and isinstance(chars[0], dict):
        first_char_keys = sorted(str(k) for k in chars[0].keys())
    log(
        f"[player_info:{bundle.endpoint_name}:{profile.name}] HTTP {result.status}, "
        f"apiCode={code}, message={message!r}, uid={redacted_uid(uid)}, "
        f"hasStatus={isinstance(status, dict)}, chars={len(chars) if isinstance(chars, list) else None}, "
        f"charInfoMap={len(char_map) if isinstance(char_map, dict) else None}, "
        f"equipmentInfoMap={len(equip_map) if isinstance(equip_map, dict) else None}"
    )
    if first_char_keys:
        log(f"[player_info:first_char_keys] {first_char_keys}")
    if structure and result.status >= 200 and result.status < 300 and has_ok_status(result.data):
        log_interesting_keys("player_info", data)
        log_structure("player_info.data", data)
    return result.status >= 200 and result.status < 300 and has_ok_status(result.data)


def test_generate_cred_endpoints(oauth_token: str) -> list[CredBundle]:
    bundles: list[CredBundle] = []

    tests: list[tuple[str, str, Callable[[], dict[str, str]]]] = [
        ("api/v1", API_GENERATE_CRED_URL, app_cred_headers),
        ("web/v1", WEB_GENERATE_CRED_URL, web_cred_headers),
    ]
    for endpoint_name, url, headers_factory in tests:
        try:
            grant_code = get_grant_code(oauth_token)
            ok, bundle, _ = generate_cred(endpoint_name, url, grant_code, headers_factory())
            if ok and bundle:
                bundles.append(bundle)
        except ProbeError as exc:
            log(f"[generate_cred:{endpoint_name}] failed: {exc}")
    return bundles


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Skland minimal probe with redacted diagnostics.")
    parser.add_argument("--structure", action="store_true", help="Print sanitized response field structure for player_info/game_cards.")
    return parser.parse_args()


def main() -> int:
    args = parse_args()
    log("Skland minimal probe for Starward planning")
    log("敏感值策略：不会打印 token/cred/sign 原文，不写文件；请不要把扫码 URL 发给别人。")
    if args.structure:
        log("结构模式：只打印字段名、类型、列表长度和样例结构，不打印具体字段值。")
    log()

    try:
        scan_id = create_scan()
        scan_url = f"hypergryph://scan_login?scanId={scan_id}"
        print_qr_or_url(scan_url)
        scan_code = poll_scan_code(scan_id)
        oauth_token = get_oauth_token_by_scan_code(scan_code)

        log("\n== Testing generate_cred_by_code endpoints ==")
        bundles = test_generate_cred_endpoints(oauth_token)
        if not bundles:
            raise ProbeError("No generate_cred_by_code endpoint produced both cred and token.")

        log("\n== Testing signed game APIs ==")
        successful_player_info = False
        for bundle in bundles:
            for profile in header_profiles():
                ok, binding_data = test_binding(bundle, profile)
                if not ok:
                    continue
                uid = pick_arknights_uid(binding_data)
                if not uid:
                    log(f"[binding:{bundle.endpoint_name}:{profile.name}] 未找到 appCode=arknights 的 UID。")
                    continue
                if test_player_info(bundle, profile, uid, structure=args.structure):
                    successful_player_info = True
                    test_game_cards(bundle, profile, structure=args.structure)

        log("\n== Summary ==")
        log(f"generate_cred endpoints with usable cred/token: {[b.endpoint_name for b in bundles]}")
        log(f"player_info usable: {successful_player_info}")
        log("请把 Summary、generate_cred 行、binding/player_info 行贴给浮浮酱；不要贴扫码 URL、token、cred、sign。")
        return 0 if successful_player_info else 2
    except KeyboardInterrupt:
        log("\n已取消。")
        return 130
    except ProbeError as exc:
        log(f"\nProbe failed: {exc}")
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
