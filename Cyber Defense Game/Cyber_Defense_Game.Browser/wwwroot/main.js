import { dotnet } from './_framework/dotnet.js'

const is_browser = typeof window != "undefined";
if (!is_browser) throw new Error(`Expected to be running in a browser`);

let currentAudio = null;

function playTrack(src) {
    stopHostMusic();
    currentAudio = new Audio(src);
    currentAudio.loop = true;
    currentAudio.play().catch(err => console.warn('Audio play blocked:', err));
}

export function playHostMusic() {
    playTrack('./audio/easy.mp3');
}

export function playDifficultyMusic(difficulty) {
    const tracks = {
        'Easy': './audio/easy.mp3',
        'Normal': './audio/normal.mp3',
        'Hard': './audio/hard.mp3',
        'IMPOSSIBLE': './audio/imposible.mp3'
    };

    const src = tracks[difficulty] || tracks['Normal'];
    playTrack(src);
}

export function stopHostMusic() {
    if (currentAudio) {
        currentAudio.pause();
        currentAudio.currentTime = 0;
        currentAudio = null;
    }
}

globalThis.getLobbyCodeFromUrl = function () {
    const params = new URLSearchParams(window.location.search);
    const code = params.get("code");
    return code && /^[0-9]{6}$/.test(code) ? code : "";
};

globalThis.scanLobbyQrCode = async function () {
    if (!window.isSecureContext) {
        throw new Error("Camera access on mobile web requires HTTPS (or localhost)");
    }
    if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
        throw new Error("Camera access is not available in this browser");
    }

    const hasNativeDetector = "BarcodeDetector" in window;
    const nativeDetector = hasNativeDetector
        ? new BarcodeDetector({ formats: ["qr_code"] })
        : null;

    // Request camera access before awaiting anything else to preserve mobile user activation.
    let stream;
    try {
        stream = await navigator.mediaDevices.getUserMedia({
            video: { facingMode: { ideal: "environment" } },
            audio: false
        });
    } catch (error) {
        const name = error && error.name ? error.name : "";
        if (name === "NotAllowedError" || name === "SecurityError") {
            throw new Error("Camera permission denied. Allow camera access for this site in your browser settings, then retry. Camera access requires HTTPS on mobile web.");
        }
        throw error;
    }

    // Load jsQR always; use it as a fallback when native BarcodeDetector finds nothing.
    let jsQRDecoder = null;
    try {
        await import("./jsQR.js");
        jsQRDecoder = globalThis.jsQR;
    } catch (error) {
        stream.getTracks().forEach(track => track.stop());
        throw error;
    }
    if (typeof jsQRDecoder !== "function") {
        stream.getTracks().forEach(track => track.stop());
        throw new Error("QR scanner fallback could not be loaded");
    }

    return new Promise((resolve) => {
        const overlay = document.createElement("div");
        overlay.style.cssText = "position:fixed;inset:0;background:rgba(0,0,0,0.9);z-index:2147483647;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:16px;padding:16px;box-sizing:border-box;";

        const video = document.createElement("video");
        video.style.cssText = "width:min(85vw,85vh);height:min(85vw,85vh);object-fit:cover;border:3px solid #00E5FF;border-radius:12px;background:#000;";
        video.srcObject = stream;
        video.muted = true;
        video.autoplay = true;
        video.playsInline = true;
        video.setAttribute("playsinline", "true");
        video.setAttribute("webkit-playsinline", "true");
        video.setAttribute("aria-label", "QR code camera preview");

        const cancelBtn = document.createElement("button");
        cancelBtn.type = "button";
        cancelBtn.textContent = "Cancel";
        cancelBtn.style.cssText = "padding:12px 28px;font-size:16px;border-radius:8px;cursor:pointer;touch-action:manipulation;";
        cancelBtn.setAttribute("aria-label", "Cancel QR scanner");

        overlay.appendChild(video);
        overlay.appendChild(cancelBtn);
        document.body.appendChild(overlay);

        let active = true;
        let animationFrameId = 0;
        const canvas = document.createElement("canvas");
        const context = canvas.getContext("2d", { willReadFrequently: true });

        const cleanup = (result) => {
            if (!active) return;
            active = false;
            cancelAnimationFrame(animationFrameId);
            stream.getTracks().forEach(track => track.stop());
            video.pause();
            video.srcObject = null;
            overlay.remove();
            resolve(result);
        };

        cancelBtn.addEventListener("click", () => cleanup(""));
        video.play().catch(() => { });

        const scanLoop = async () => {
            if (!active) return;
            try {
                if (video.readyState >= HTMLMediaElement.HAVE_ENOUGH_DATA &&
                    video.videoWidth > 0 && video.videoHeight > 0) {

                    let rawValue = nativeDetector
                        ? await scanWithNativeDetector(nativeDetector, video)
                        : "";

                    // Native BarcodeDetector can be present but fail to recognize a QR code.
                    if (!rawValue) rawValue = scanWithJsQR(jsQRDecoder, video, canvas, context);

                    if (!active) return;
                    if (rawValue) {
                        cleanup(rawValue);
                        return;
                    }
                }
            } catch (_) { }
            if (active) animationFrameId = requestAnimationFrame(scanLoop);
        };

        animationFrameId = requestAnimationFrame(scanLoop);
    });

    async function scanWithNativeDetector(detector, video) {
        try {
            const codes = await detector.detect(video);
            return codes.length > 0 && codes[0].rawValue ? codes[0].rawValue : "";
        } catch (_) {
            return "";
        }
    }

    function scanWithJsQR(decoder, video, canvas, context) {
        if (!context) return "";
        canvas.width = video.videoWidth;
        canvas.height = video.videoHeight;
        context.drawImage(video, 0, 0, canvas.width, canvas.height);
        const imageData = context.getImageData(0, 0, canvas.width, canvas.height);
        const result = decoder(imageData.data, imageData.width, imageData.height, { inversionAttempts: "attemptBoth" });
        return result && result.data ? result.data : "";
    }
};

const dotnetRuntime = await dotnet
    .withDiagnosticTracing(false)
    .withApplicationArgumentsFromQuery()
    .create();

const config = dotnetRuntime.getConfig();
const sharedExports = await dotnetRuntime.getAssemblyExports("Cyber_Defense_Game");

const joinInputs = new Map();
globalThis.updateMobileJoinField = (kind, x, y, width, height, viewWidth, viewHeight, visible, enabled, value) => {
    if (!('ontouchstart' in window || navigator.maxTouchPoints > 0)) return;
    const root = document.getElementById('out');
    if (!root || viewWidth <= 0 || viewHeight <= 0) return;
    let input = joinInputs.get(kind);
    if (!input) {
        input = document.createElement('input');
        input.type = 'text';
        input.inputMode = kind === 'code' ? 'numeric' : 'text';
        input.autocomplete = kind === 'code' ? 'off' : 'name';
        input.placeholder = kind === 'code' ? '123456' : 'Enter your name';
        input.setAttribute('aria-label', kind === 'code' ? 'Lobby code' : 'Your name');
        if (kind === 'code') input.maxLength = 6;
        Object.assign(input.style, { position: 'fixed', zIndex: '1000', boxSizing: 'border-box', border: '2px solid #4fc3f7', borderRadius: '14px', padding: '0 16px', background: '#111b2e', color: '#ffffff', WebkitTextFillColor: '#ffffff', caretColor: '#ffffff', fontSize: '20px', fontFamily: 'sans-serif' });
        input.addEventListener('input', () => {
            if (kind === 'code') input.value = input.value.replace(/[^0-9]/g, '').slice(0, 6);
            sharedExports?.Cyber_Defense_Game?.Views?.BrowserInput?.OnNativeJoinInput(kind, input.value);
        });
        document.body.appendChild(input);
        joinInputs.set(kind, input);
    }
    const rect = root.getBoundingClientRect();
    const sx = rect.width / viewWidth, sy = rect.height / viewHeight;
    Object.assign(input.style, { left: `${rect.left + x * sx}px`, top: `${rect.top + y * sy}px`, width: `${width * sx}px`, height: `${height * sy}px`, display: visible && enabled && width > 0 && height > 0 ? 'block' : 'none' });
    input.disabled = !enabled;
    if (document.activeElement !== input && input.value !== value) input.value = value;
};
globalThis.removeMobileJoinFields = () => {
    for (const input of joinInputs.values()) input.remove();
    joinInputs.clear();
};

if ('ontouchstart' in window || navigator.maxTouchPoints > 0) {
    let buffer = "";

    document.addEventListener('focusin', function (e) {
        const target = e.target;
        if (target?.classList?.contains('avalonia-input-element')) {
            buffer = "";
            target.value = "";
        }
    }, true);

    document.addEventListener('beforeinput', function (e) {
        if (!e.isTrusted) return;
        const target = e.target;
        if (!target?.classList?.contains('avalonia-input-element')) return;

        const bridge = sharedExports?.Cyber_Defense_Game?.Views?.BrowserInput;
        if (!bridge) return;

        e.preventDefault();

        if (e.inputType === 'deleteContentBackward') {
            buffer = buffer.slice(0, -1);
        } else if (e.data) {
            buffer += e.data;
        }

        target.value = "";
        bridge.OnMobileSetText(buffer);
    }, true);
}

await dotnetRuntime.runMain(config.mainAssemblyName, [globalThis.location.href]);
