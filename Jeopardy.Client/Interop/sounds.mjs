// Web Audio playback of the board's music and sound effects. A sound without a file stays silent.

const FADE_OUT_SECONDS = 0.15;
const TARGET_LOUDNESS = 0.2;
const LOUDNESS_WINDOW_SECONDS = 0.4;

/** Returns the gain that brings the loudest part of the sound to the target loudness without clipping. */
function levellingGain(buffer) {
    const channels = Array.from({ length: buffer.numberOfChannels }, (_, i) => buffer.getChannelData(i));
    const windowLength = Math.min(buffer.length, Math.round(LOUDNESS_WINDOW_SECONDS * buffer.sampleRate));
    let peak = 0;
    let loudest = 0;
    for (let start = 0; start + windowLength <= buffer.length; start += windowLength) {
        let sum = 0;
        for (const samples of channels) {
            for (let i = start; i < start + windowLength; i++) {
                sum += samples[i] ** 2;
                peak = Math.max(peak, Math.abs(samples[i]));
            }
        }
        loudest = Math.max(loudest, Math.sqrt(sum / (windowLength * channels.length)));
    }
    return loudest === 0 ? 1 : Math.min(TARGET_LOUDNESS / loudest, 0.95 / peak);
}

export function openSounds() {
    const context = new AudioContext();
    // Browsers keep audio suspended until someone clicks or presses a key on the page.
    const unlock = () => context.resume();
    addEventListener("pointerdown", unlock);
    addEventListener("keydown", unlock);

    const loaded = new Map();
    let music = null;
    let resumeAt = 0;
    let effect = null;

    async function load(name) {
        const response = await fetch(`/sounds/${name}.mp3`);
        if (!response.ok) return null;
        const buffer = await context.decodeAudioData(await response.arrayBuffer());
        return { buffer, level: levellingGain(buffer) };
    }

    function start({ buffer, level }, { offset = 0, loop = null } = {}) {
        const source = new AudioBufferSourceNode(context, { buffer, loop: loop !== null, loopStart: loop?.start, loopEnd: loop?.end });
        const gain = new GainNode(context, { gain: level });
        source.connect(gain).connect(context.destination);
        source.start(0, offset);
        return {
            fadeOut() {
                const now = context.currentTime;
                gain.gain.setValueAtTime(level, now);
                gain.gain.linearRampToValueAtTime(0, now + FADE_OUT_SECONDS);
                source.stop(now + FADE_OUT_SECONDS);
            },
        };
    }

    function running() {
        return new Promise((resolve) => {
            const check = () => {
                if (context.state !== "running") return;
                context.removeEventListener("statechange", check);
                resolve();
            };
            context.addEventListener("statechange", check);
            check();
        });
    }

    function pauseMusic() {
        if (!music) return;
        const { sound, startedAt, offset, loop } = music;
        music = null;
        if (!sound) return;
        const position = offset + context.currentTime - startedAt;
        resumeAt = position < loop.end ? position : loop.start + ((position - loop.start) % (loop.end - loop.start));
        sound.fadeOut();
    }

    function stopEffect() {
        effect?.sound?.fadeOut();
        effect = null;
    }

    return {
        load(name) {
            loaded.set(name, load(name));
        },
        async playMusic(name, loop) {
            if (music) return;
            const playing = (music = { sound: null, startedAt: 0, offset: resumeAt, loop });
            const file = await loaded.get(name);
            if (!file || music !== playing) return;
            playing.sound = start(file, { offset: playing.offset, loop });
            playing.startedAt = context.currentTime;
        },
        pauseMusic,
        stopMusic() {
            pauseMusic();
            resumeAt = 0;
        },
        async playEffect(name) {
            stopEffect();
            const playing = (effect = { sound: null });
            const dueAt = performance.now();
            const [file] = await Promise.all([loaded.get(name), running()]);
            if (!file || effect !== playing) return;
            // A sound that had to wait for a click joins in partway, in step with what's on screen.
            const lateBy = (performance.now() - dueAt) / 1000;
            if (lateBy < file.buffer.duration) playing.sound = start(file, { offset: lateBy });
        },
        stopEffect,
        onBlockedChange(handler) {
            const report = () => handler(context.state !== "running");
            context.addEventListener("statechange", report);
            report();
        },
        dispose() {
            removeEventListener("pointerdown", unlock);
            removeEventListener("keydown", unlock);
            context.close();
        },
    };
}

export const load = (sounds, name) => sounds.load(name);
export const playMusic = (sounds, name, start, end) => void sounds.playMusic(name, { start, end });
export const pauseMusic = (sounds) => sounds.pauseMusic();
export const stopMusic = (sounds) => sounds.stopMusic();
export const playEffect = (sounds, name) => void sounds.playEffect(name);
export const stopEffect = (sounds) => sounds.stopEffect();
export const onBlockedChange = (sounds, handler) => sounds.onBlockedChange(handler);
export const dispose = (sounds) => sounds.dispose();
