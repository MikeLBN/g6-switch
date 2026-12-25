# Starts the released DropDeck and G6 Switch, presses "Add to DropDeck" in the real tray menu and looks at what DropDeck got.
import ctypes as C, ctypes.wintypes as W, json, os, subprocess, sys, time
from PIL import ImageGrab
u = C.WinDLL('user32'); u.SetProcessDPIAware()
dd, g6 = os.path.abspath('dd/DropDeck.exe'), os.path.abspath('out/G6Switch.exe'); os.makedirs('pics', exist_ok=True)
def shot(n): ImageGrab.grab(include_layered_windows=True).save('pics/%s.png' % n)
def ps(cmd): r = subprocess.run(['powershell', '-NoProfile', '-Command', cmd], capture_output=True, text=True, timeout=40); return (r.stdout + r.stderr).strip()
def wins(cls=None):
    r = []; P = C.WINFUNCTYPE(C.c_bool, W.HWND, W.LPARAM)
    def f(h, l):
        t = C.create_unicode_buffer(200); u.GetWindowTextW(h, t, 200); p = W.DWORD(); u.GetWindowThreadProcessId(h, C.byref(p)); r.append((h, t.value, p.value, bool(u.IsWindowVisible(h)))); return True
    u.EnumWindows(P(f), 0); return r
UIA = "Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes;$root=[Windows.Automation.AutomationElement]::RootElement;"
def menu(p):
    """right-click on the tray icon, as Windows tells it to the program: message 0x800 with WM_RBUTTONUP to its icon windows"""
    P = C.WINFUNCTYPE(C.c_bool, W.HWND, W.LPARAM)
    for h, t, pid, v in wins():
        if pid == p.pid: u.PostMessageW(W.HWND(h), 0x800, 0, 0x205)
    time.sleep(1.5)
def press(name):
    return ps(UIA + "$c=New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty,'%s');$b=$root.FindFirst('Descendants',$c);if($b){$b.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke();'pressed'}else{'not found'}" % name)
g = subprocess.Popen([g6]); time.sleep(3)
menu(g); shot('1-menu'); print('CHECK without DropDeck', press('Add to DropDeck')); time.sleep(2); shot('2-no-dropdeck')
d = subprocess.Popen([dd]); time.sleep(6)
cfg = os.path.join(os.environ['APPDATA'], 'DropDeck', 'config.json'); print('CHECK before', json.load(open(cfg, encoding='utf-8-sig'))['island'].get('toggles'))
for k in range(2):
    menu(g); print('CHECK press', press('Add to DropDeck')); time.sleep(6)
i = json.load(open(cfg, encoding='utf-8-sig'))['island']; print('CHECK after', json.dumps(i.get('toggles')), i['quick']); shot('3-added')
t = (i.get('toggles') or [{}])[0]
for k in ('state', 'on', 'off'):
    if t.get(k): p = subprocess.Popen(t[k]); print('CHECK runs', k, p.wait(20))
for h, n, p, v in wins():
    if n == 'DropDeck Control Center': u.PostMessageW(W.HWND(h), 0x10, 0, 0)
time.sleep(2); w = u.GetSystemMetrics(0)
u.SetCursorPos(w // 2, 5); time.sleep(.2); u.SetCursorPos(w // 2, 20); time.sleep(3); shot('4-island')
print('CHECK alive', g.poll(), d.poll())
subprocess.run(['taskkill', '/IM', 'DropDeck.exe', '/F'], capture_output=True); g.kill()
