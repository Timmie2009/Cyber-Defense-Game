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

if ('ontouchstart' in window || navigator.maxTouchPoints > 0) {
    let buffer = "";
    let composing = false;
    let compositionBase = "";
    let compositionText = "";
    let justCommitted = null;

    const isInput = target => target && (target.tagName === 'INPUT' || target.tagName === 'TEXTAREA');
    const send = () => sharedExports?.Cyber_Defense_Game?.Views?.BrowserInput?.OnMobileSetText(buffer);

    document.addEventListener('focusin', function (e) {
        const target = e.target;
        if (isInput(target)) {
            buffer = "";
            composing = false;
            compositionBase = compositionText = "";
            justCommitted = null;
            target.value = "";
        }
    }, true);

    document.addEventListener('compositionstart', function (e) {
        if (!e.isTrusted || !isInput(e.target)) return;
        composing = true;
        compositionBase = buffer;
        compositionText = "";
        e.stopImmediatePropagation();
    }, true);

    document.addEventListener('compositionupdate', function (e) {
        if (!e.isTrusted || !isInput(e.target)) return;
        e.stopImmediatePropagation();
    }, true);

    document.addEventListener('compositionend', function (e) {
        if (!e.isTrusted || !isInput(e.target) || !composing) return;
        e.stopImmediatePropagation();
        compositionText = e.data ?? compositionText;
        buffer = compositionBase + compositionText;
        composing = false;
        justCommitted = compositionText;
        setTimeout(() => { justCommitted = null; }, 0);
        send();
    }, true);

    document.addEventListener('beforeinput', function (e) {
        if (!e.isTrusted) return;
        const target = e.target;
        if (!target || (target.tagName !== 'INPUT' && target.tagName !== 'TEXTAREA')) return;

        const bridge = sharedExports?.Cyber_Defense_Game?.Views?.BrowserInput;
        if (!bridge) return;

        e.preventDefault();
        // This handler forwards the input itself; Avalonia must not process it again.
        e.stopImmediatePropagation();

        if (e.inputType === 'insertCompositionText') {
            if (!composing) { composing = true; compositionBase = buffer; }
            compositionText = e.data ?? "";
            buffer = compositionBase + compositionText;
        } else if (e.inputType === 'deleteContentBackward') {
            buffer = buffer.slice(0, -1);
        } else if (e.data && composing && e.data === compositionText) {
            // Some keyboards send a separate commit for the same composition.
        } else if (e.data && justCommitted !== null && e.data === justCommitted) {
            justCommitted = null;
        } else if (e.data) {
            buffer += e.data;
        }

        target.value = "";
        bridge.OnMobileSetText(buffer);
    }, true);
}

await dotnetRuntime.runMain(config.mainAssemblyName, [globalThis.location.href]);
