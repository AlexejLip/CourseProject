#!/bin/bash
set -e

# Xvfb не создаёт этот каталог от имени непривилегированного пользователя.
mkdir -p /tmp/.X11-unix
chmod 1777 /tmp/.X11-unix
# После перезапуска контейнера остаются блокировки предыдущего X-сервера.
rm -f /tmp/.X99-lock /tmp/.X11-unix/X99

export DISPLAY=:99
# Тема курсора X11: без неё в Xvfb курсор невидим, и нечего показывать в кадре.
export XCURSOR_THEME=whiteglass

# Виртуальный экран: приложение не зависит от X-сервера хоста.
Xvfb :99 -screen 0 "${X11_RESOLUTION:-1920x1080}x24" -ac +extension GLX +render -noreset &
xvfb_pid=$!

# Ждём, пока X-сервер начнёт отвечать, иначе x11vnc упадёт на гонке старта.
for _ in $(seq 1 50); do
    DISPLAY=:99 xdpyinfo >/dev/null 2>&1 && break
    sleep 0.2
done

# Без window manager'а X11 игнорирует запрос FullScreen/Maximize:
# окно остаётся 1540x960 в левом верхнем углу, поэтому запускаем openbox.
openbox --sm-disable &
wm_pid=$!
sleep 1

# VNC-сервер и веб-клиент noVNC (порт 6080 наружу).
# Курсор рисуется X-сервером (тема whiteglass) и попадает в кадр обычным
# размером; noVNC при этом прячет браузерный курсор, чтобы не дублировать.
x11vnc -display :99 -rfbport 5900 -shared -forever -nopw -noxdamage &
vnc_pid=$!

NOVNC_WEB="${NOVNC_WEB:-/usr/share/novnc}"
if [ -d "$NOVNC_WEB" ]; then
    websockify --web="$NOVNC_WEB" 6080 127.0.0.1:5900 &
    websockify_pid=$!
else
    echo "noVNC: каталог $NOVNC_WEB не найден" >&2
fi

# Приложение стартует автоматически; логи доступны через docker compose logs.
if [ "${START_APP:-1}" = "1" ]; then
    (
        cd /workspace
        dotnet run --project src/HomeBuilder.Presentation
    ) &
    app_pid=$!
fi

cleanup() {
    kill "$app_pid" "$websockify_pid" "$vnc_pid" "$wm_pid" "$xvfb_pid" 2>/dev/null || true
}
trap cleanup EXIT INT TERM

wait
