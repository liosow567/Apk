#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
《回廊之诗》全自动云端打包编排器
======================================
一条命令完成：推送工程(含31M二进制) -> 写入 GitHub Secrets ->
触发云端构建 -> 轮询 -> 下载 APK 到工作区。

用法（凭证通过环境变量提供，绝不写入文件）：
    export GH_PAT="github_pat_xxx"          # 勾选 repo 权限的 Personal Access Token
    export UNITY_EMAIL="you@example.com"    # Unity 账号邮箱
    export UNITY_PASSWORD="yourpass"        # Unity 账号密码
    export UNITY_LICENSE_ULF="$(cat /path/to/Unity_lic.ulf)"   # 许可证文件内容
    python3 auto_build.py

仓库默认 liosow567/Apk，可用 REPO 环境变量覆盖。
"""

import base64
import os
import subprocess
import sys
import time
import urllib.request
import urllib.error
import json

OWNER = os.environ.get("REPO_OWNER", "liosow567")
REPO = os.environ.get("REPO", "Apk")
BRANCH = "main"
WORKFLOW = "build-apk.yml"
PROJ = os.path.dirname(os.path.abspath(__file__))

REQUIRED = {
    "GH_PAT": "GitHub Personal Access Token (repo 权限)",
    "UNITY_EMAIL": "Unity 账号邮箱",
    "UNITY_PASSWORD": "Unity 账号密码",
    "UNITY_LICENSE_ULF": "Unity 许可证 .ulf 文件内容",
}


def die(msg):
    print(f"[错误] {msg}")
    sys.exit(1)


def check_env():
    missing = [k for k in REQUIRED if not os.environ.get(k)]
    if missing:
        for k in missing:
            print(f"  缺少 {k}: {REQUIRED[k]}")
        die("请先导出所有必需的环境变量后重试")


def api(method, path, token, payload=None, raw=False):
    """调用 GitHub REST API。raw=True 时直接返回字节流。"""
    url = f"https://api.github.com{path}"
    data = json.dumps(payload).encode() if payload is not None else None
    req = urllib.request.Request(url, data=data, method=method)
    req.add_header("Authorization", f"Bearer {token}")
    req.add_header("Accept", "application/vnd.github+json")
    req.add_header("X-GitHub-Api-Version", "2022-11-28")
    req.add_header("User-Agent", "huilang-auto-build")
    if data:
        req.add_header("Content-Type", "application/json")
    with urllib.request.urlopen(req, timeout=60) as resp:
        body = resp.read()
        return body if raw else (json.loads(body) if body else None)


def push_project(token):
    """用 PAT 推送完整工程（含二进制）到仓库。"""
    print("==> [1/5] 推送完整工程到 GitHub ...")
    remote = f"https://{token}@github.com/{OWNER}/{REPO}.git"
    env = os.environ.copy()
    env["GIT_TERMINAL_PROMPT"] = "0"
    cmds = [
        ["git", "init", "-q"],
        ["git", "config", "user.email", "builder@huilang.local"],
        ["git", "config", "user.name", "Huilang Builder"],
        ["git", "remote", "remove", "origin"],
        ["git", "remote", "add", "origin", remote],
        ["git", "add", "-A"],
        ["git", "commit", "-qm", "build: 回廊之诗 三章完整工程"],
    ]
    for c in cmds:
        r = subprocess.run(c, cwd=PROJ, env=env, capture_output=True, text=True)
        # init/config/remote remove 在干净环境可能无输出，commit 无改动会返回非0， tolerate
        if c[0] == "git" and c[1] == "commit" and r.returncode != 0:
            if "nothing to commit" in (r.stdout + r.stderr):
                continue
            die(f"git commit 失败: {r.stderr[:300]}")
    r = subprocess.run(
        ["git", "push", "-q", "-f", "origin", f"HEAD:{BRANCH}"],
        cwd=PROJ, env=env, capture_output=True, text=True,
    )
    if r.returncode != 0:
        die(f"git push 失败（检查 PAT 是否勾选 repo 写权限）: {r.stderr[:400]}")
    print("    ✅ 工程已推送")


def set_secret(token, name, value):
    """用仓库公钥加密并写入 Actions Secret。"""
    key = api("GET", f"/repos/{OWNER}/{REPO}/actions/secrets/public-key", token)
    pub = base64.b64decode(key["key"])
    # 用 PyNaCl sealed box 加密
    try:
        from nacl.public import PublicKey, SealedBox
    except ImportError:
        die("需要 PyNaCl: pip3 install pynacl")
    enc = SealedBox(PublicKey(pub)).encrypt(value.encode("utf-8"))
    api(
        "PUT", f"/repos/{OWNER}/{REPO}/actions/secrets/{name}", token,
        {"encrypted_value": base64.b64encode(enc).decode(), "key_id": key["key_id"]},
    )


def write_secrets(token):
    print("==> [2/5] 写入 GitHub Actions Secrets ...")
    secrets = {
        "UNITY_LICENSE": os.environ["UNITY_LICENSE_ULF"],
        "UNITY_EMAIL": os.environ["UNITY_EMAIL"],
        "UNITY_PASSWORD": os.environ["UNITY_PASSWORD"],
    }
    for name, val in secrets.items():
        set_secret(token, name, val)
        print(f"    ✅ {name}")
    # workflow_dispatch 需要 workflow 文件在默认分支存在


def trigger_build(token):
    print("==> [3/5] 触发云端构建 ...")
    # 先确认 workflow 已推送到远程
    api("POST", f"/repos/{OWNER}/{REPO}/actions/workflows/{WORKFLOW}/dispatches",
        token, {"ref": BRANCH})
    time.sleep(3)
    runs = api("GET", f"/repos/{OWNER}/{REPO}/actions/workflows/{WORKFLOW}/runs?per_page=1", token)
    if not runs.get("workflow_runs"):
        die("未找到构建任务，workflow 可能未生效")
    run_id = runs["workflow_runs"][0]["id"]
    print(f"    ✅ 已触发 run #{run_id}")
    return run_id


def poll_build(token, run_id):
    print("==> [4/5] 等待构建完成（首次 Unity 构建约 10-20 分钟）...")
    last = ""
    while True:
        run = api("GET", f"/repos/{OWNER}/{REPO}/actions/runs/{run_id}", token)
        status = run["status"]
        conclusion = run.get("conclusion")
        if status != last:
            print(f"    状态: {status}" + (f" / {conclusion}" if conclusion else ""))
            last = status
        if status == "completed":
            if conclusion != "success":
                die(f"构建失败: {conclusion}（到 Actions 页面查看日志）")
            print("    ✅ 构建成功")
            return run_id
        time.sleep(30)


def download_apk(token, run_id):
    print("==> [5/5] 下载 APK ...")
    arts = api("GET", f"/repos/{OWNER}/{REPO}/actions/runs/{run_id}/artifacts", token)
    apks = [a for a in arts.get("artifacts", []) if "APK" in a["name"]]
    if not apks:
        die("未找到 APK 产物")
    url = apks[0]["archive_download_url"]
    req = urllib.request.Request(url)
    req.add_header("Authorization", f"Bearer {token}")
    req.add_header("User-Agent", "huilang-auto-build")
    with urllib.request.urlopen(req, timeout=120) as resp:
        data = resp.read()
    import io
    import zipfile
    z = zipfile.ZipFile(io.BytesIO(data))
    out = os.path.join("/workspace", "回廊之诗.apk")
    z.extractall(os.path.dirname(out))
    print(f"    ✅ APK 已下载: {out} ({os.path.getsize(out)//1024//1024} MB)")
    return out


def main():
    check_env()
    token = os.environ["GH_PAT"]
    push_project(token)
    write_secrets(token)
    run_id = trigger_build(token)
    poll_build(token, run_id)
    apk = download_apk(token, run_id)
    print(f"\n🎉 完成: {apk}")


if __name__ == "__main__":
    main()
