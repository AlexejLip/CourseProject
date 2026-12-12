# SDK + нативные библиотеки Skia + виртуальный дисплей (Xvfb + VNC + noVNC).
FROM mcr.microsoft.com/dotnet/sdk:10.0

RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        libfontconfig1 \
        libfreetype6 \
        libx11-6 \
        libice6 \
        libsm6 \
        libxext6 \
        libxrender1 \
        libxrandr2 \
        libxi6 \
        libxcursor1 \
        libxfixes3 \
        libgl1 \
        libegl1 \
        libglib2.0-0 \
        fonts-dejavu-core \
        xvfb \
        x11-utils \
        x11-xserver-utils \
        openbox \
        x11vnc \
        novnc \
        websockify \
        xcursor-themes \
    && rm -rf /var/lib/apt/lists/*

COPY scripts/entrypoint.sh /usr/local/bin/entrypoint.sh
COPY scripts/novnc-index.html /usr/share/novnc/index.html
RUN chmod +x /usr/local/bin/entrypoint.sh

WORKDIR /workspace
ENTRYPOINT ["/usr/local/bin/entrypoint.sh"]
