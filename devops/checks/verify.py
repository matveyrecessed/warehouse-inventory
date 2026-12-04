"""Run in an isolated Docker Compose project and save the actual console output."""
from pathlib import Path
import json
import os
import socket
import subprocess
import sys
import time
from urllib import error, request
from uuid import uuid4

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "docs" / "compose-check.txt"
PROJECT = "warehouse-check-" + uuid4().hex[:8]
with socket.socket() as sock:
    sock.bind(("127.0.0.1", 0))
    PORT = sock.getsockname()[1]
BASE = f"http://127.0.0.1:{PORT}"
ENV = dict(os.environ, WAREHOUSE_PORT=str(PORT), WAREHOUSE_DB_PASSWORD="warehouse_check")
compose = ["docker", "compose", "-p", PROJECT, "-f", "docker-compose.yml"]

def log(text):
    print(text, flush=True)
    with OUT.open("a", encoding="utf-8") as file:
        file.write(text + "\n")

def run(*args, check=True):
    log("$ " + " ".join(compose + list(args)))
    result = subprocess.run(compose + list(args), cwd=ROOT, env=ENV, text=True,
                            encoding="utf-8", errors="replace", stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT)
    log(result.stdout.rstrip())
    if check: result.check_returncode()

def api(method, path, status, data=None):
    raw = None if data is None else json.dumps(data).encode()
    req = request.Request(BASE + path, data=raw, method=method, headers={"Content-Type": "application/json"})
    try:
        response = request.urlopen(req, timeout=20)
    except error.HTTPError as exc:
        response = exc
    with response:
        body = response.read().decode()
        log(f"{method} {path}  {'' if data is None else json.dumps(data)}\nHTTP {response.status}  {body}")
        if response.status != status:
            raise RuntimeError(f"Expected {status}, received {response.status}")
        return json.loads(body) if body else None

def ready():
    for _ in range(90):
        try:
            with request.urlopen(BASE + "/health", timeout=2) as res:
                if json.load(res)["status"] == "ok": return
        except (OSError, ValueError):
            pass
        time.sleep(1)
    raise RuntimeError("Gateway or database did not become ready")

def verify():
    run("up", "-d", "--build")
    ready()
    run("ps")
    item = api("POST", "/products", 201, {"name":"USB cable","quantity":10,"unit":"pcs"})
    path = "/products/" + str(item["id"])
    assert api("GET", path, 200)["quantity"] == 10
    assert any(p["id"] == item["id"] for p in api("GET","/products",200))
    assert api("PUT", path, 200, {"name":"USB-C cable","quantity":12,"unit":"pcs"})["name"] == "USB-C cable"
    def move(kind, count, status):
        return api("POST","/movements",status,{"productId":item["id"],"type":kind,"quantity":count})
    assert move("receipt",5,200)["after"] == 17
    assert move("issue",4,200)["after"] == 13
    move("issue",14,409)
    report = api("POST","/reports",201)
    report_path = "/reports/" + report["id"]
    assert any(p["id"]==item["id"] and p["quantity"]==13 for p in report["products"])
    run("logs","--no-color","--tail","20")
    run("down")
    run("up","-d")
    ready()
    assert api("GET", path, 200)["quantity"] == 13
    assert api("GET", report_path, 200) == report
    api("DELETE", path, 204)
    api("GET", path, 404)
    run("ps")
    log("PASS: CRUD, receipt, issue, refusal of excessive issue, report and persistence.")

if __name__ == "__main__":
    OUT.write_text("", encoding="utf-8")
    try:
        verify()
    except Exception as exc:
        log("FAILED: " + str(exc))
        run("logs","--no-color","--tail","30",check=False)
        sys.exit(1)
    finally:
        # Only the unique test project created by this invocation is removed.
        run("down", "--volumes", check=False)

