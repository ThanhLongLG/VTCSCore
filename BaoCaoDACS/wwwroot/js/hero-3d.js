// Progressive 3D hero scene for VCT Score (octagonal mat + flowing belt ribbon)

const DESKTOP_QUERY = "(min-width: 992px)";
const REDUCED_MOTION_QUERY = "(prefers-reduced-motion: reduce)";

const MAX_DPR = 1.75;
const INTRO_DURATION = 1.6;
const SWAY_PERIOD = 16;
const FPS_SAMPLE_FRAMES = 90;
const MIN_AVERAGE_FPS = 30;

const RIBBON_SEGMENTS = 120;
const RIBBON_CROSS_POINTS = 4;
const RIBBON_TABLE_STEPS = 240;
const RIBBON_WIDTH = 0.25;
const RIBBON_W_OFFSETS = [-0.5, -0.34, 0.34, 0.5];
const RIBBON_N_OFFSETS = [-0.008, 0.01, 0.01, -0.008];
const RIBBON_V_COORDS = [0, 0.16, 0.84, 1];

const COLORS = {
    matBase: 0x1c314a,
    matMain: 0x2b4767,
    matInner: 0x35567b,
    ringLines: 0x8fa6c0,
    cornerBlue: 0x3e6a99,
    cornerRed: 0xb4534c,
    rimWarm: 0xd4b483,
    fillCool: 0x9fb8d6,
    hemiGround: 0x16263c,
    keyLight: 0xf2efea,
    fog: 0x182b44
};

let hasLoggedInfo = false;

function logInfoOnce(message, detail) {
    if (hasLoggedInfo) {
        return;
    }
    hasLoggedInfo = true;
    if (detail !== undefined) {
        console.info(`[hero-3d] ${message}`, detail);
    } else {
        console.info(`[hero-3d] ${message}`);
    }
}

function isForcedMode() {
    try {
        return new URLSearchParams(window.location.search).get("hero3d") === "force";
    } catch {
        return false;
    }
}

function probeWebGL2(requireHardware) {
    try {
        const probe = document.createElement("canvas");
        const gl = probe.getContext("webgl2", {
            alpha: true,
            antialias: true,
            failIfMajorPerformanceCaveat: requireHardware
        });
        if (!gl) {
            return false;
        }
        // Release the probe context immediately to avoid consuming a WebGL context slot.
        gl.getExtension("WEBGL_lose_context")?.loseContext();
        return true;
    } catch {
        return false;
    }
}

function passesEnvironmentChecks(stage, forced) {
    if (!stage || !stage.dataset.threeSrc) {
        return false;
    }
    if (!window.matchMedia) {
        return false;
    }
    if (!window.matchMedia(DESKTOP_QUERY).matches) {
        return false;
    }
    if (window.matchMedia(REDUCED_MOTION_QUERY).matches) {
        return false;
    }
    if (navigator.connection?.saveData === true) {
        return false;
    }
    if (!forced) {
        if ((navigator.deviceMemory ?? 8) < 4) {
            return false;
        }
        if ((navigator.hardwareConcurrency ?? 8) < 4) {
            return false;
        }
    }
    return probeWebGL2(!forced);
}

function easeOutCubic(t) {
    const inv = 1 - t;
    return 1 - inv * inv * inv;
}

function createCircleLoop(THREE, radius, y, segments, material) {
    const positions = new Float32Array(segments * 3);
    for (let i = 0; i < segments; i++) {
        const angle = (i / segments) * Math.PI * 2;
        positions[i * 3] = Math.cos(angle) * radius;
        positions[i * 3 + 1] = y;
        positions[i * 3 + 2] = Math.sin(angle) * radius;
    }
    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute("position", new THREE.BufferAttribute(positions, 3));
    return new THREE.LineLoop(geometry, material);
}

function createCenterMark(THREE, y, material) {
    const group = new THREE.Group();
    const ring = createCircleLoop(THREE, 0.16, y, 40, material);
    ring.renderOrder = 3;
    group.add(ring);

    const cross = new Float32Array([
        -0.08, y, 0, 0.08, y, 0,
        0, y, -0.08, 0, y, 0.08,
        // Subtle competitor starting dashes aligned toward opposite corners
        -0.44, y, 0.14, -0.34, y, 0.24,
        0.34, y, -0.24, 0.44, y, -0.14
    ]);
    const crossGeo = new THREE.BufferGeometry();
    crossGeo.setAttribute("position", new THREE.BufferAttribute(cross, 3));
    const lines = new THREE.LineSegments(crossGeo, material);
    lines.renderOrder = 3;
    group.add(lines);

    return group;
}

function createCornerMarker(THREE, colorHex, x, y, z, ringMat, track) {
    const group = new THREE.Group();
    group.position.set(x, y, z);

    const padGeo = new THREE.CylinderGeometry(0.125, 0.142, 0.022, 8);
    const padMat = new THREE.MeshStandardMaterial({
        color: colorHex,
        roughness: 0.56,
        metalness: 0.08,
        transparent: true,
        opacity: 1
    });
    const pad = new THREE.Mesh(padGeo, padMat);
    pad.rotation.y = Math.PI / 8;
    pad.renderOrder = 4;
    group.add(pad);

    const halo = createCircleLoop(THREE, 0.185, 0.012, 32, ringMat);
    halo.renderOrder = 4;
    group.add(halo);

    track.geometries.push(padGeo, halo.geometry);
    track.materials.push(padMat);
    track.fadeMaterials.push({ material: padMat, targetOpacity: 1, becomesOpaque: true });
    return group;
}

function createContactShadowTexture(THREE) {
    const size = 256;
    const canvas = document.createElement("canvas");
    canvas.width = size;
    canvas.height = size;
    const ctx = canvas.getContext("2d");

    if (ctx) {
        const cx = size * 0.5;
        const cy = size * 0.5;
        const grad = ctx.createRadialGradient(cx, cy, size * 0.06, cx, cy, size * 0.48);
        grad.addColorStop(0, "rgba(10, 19, 34, 0.42)");
        grad.addColorStop(0.45, "rgba(10, 19, 34, 0.22)");
        grad.addColorStop(0.78, "rgba(10, 19, 34, 0.06)");
        grad.addColorStop(1, "rgba(10, 19, 34, 0)");
        ctx.fillStyle = grad;
        ctx.fillRect(0, 0, size, size);
    }

    const texture = new THREE.CanvasTexture(canvas);
    texture.colorSpace = THREE.SRGBColorSpace;
    return texture;
}

function createRibbonTexture(THREE) {
    const width = 1024;
    const height = 128;
    const canvas = document.createElement("canvas");
    canvas.width = width;
    canvas.height = height;
    const ctx = canvas.getContext("2d");

    if (ctx) {
        // Woven belt base (#C95D53) with subtle edge shading for thickness feel
        const baseGrad = ctx.createLinearGradient(0, 0, 0, height);
        baseGrad.addColorStop(0, "#A9483F");
        baseGrad.addColorStop(0.14, "#C95D53");
        baseGrad.addColorStop(0.5, "#D1685E");
        baseGrad.addColorStop(0.86, "#C95D53");
        baseGrad.addColorStop(1, "#A6453C");
        ctx.fillStyle = baseGrad;
        ctx.fillRect(0, 0, width, height);

        // Subtle woven cotton grain
        ctx.fillStyle = "rgba(255, 244, 236, 0.045)";
        for (let y = 4; y < height; y += 6) {
            ctx.fillRect(0, y, width, 1);
        }
        ctx.fillStyle = "rgba(24, 14, 14, 0.04)";
        for (let x = 0; x < width; x += 10) {
            ctx.fillRect(x, 0, 1, height);
        }

        // Fine lighter outer and quilted inner stitching lines
        ctx.save();
        ctx.lineCap = "round";

        ctx.strokeStyle = "rgba(238, 206, 194, 0.58)";
        ctx.lineWidth = 1.6;
        ctx.setLineDash([10, 7]);
        for (const yRatio of [0.18, 0.82]) {
            const y = Math.round(height * yRatio) + 0.5;
            ctx.beginPath();
            ctx.moveTo(0, y);
            ctx.lineTo(width, y);
            ctx.stroke();
        }

        ctx.strokeStyle = "rgba(238, 206, 194, 0.26)";
        ctx.lineWidth = 1.2;
        ctx.setLineDash([8, 8]);
        for (const yRatio of [0.39, 0.61]) {
            const y = Math.round(height * yRatio) + 0.5;
            ctx.beginPath();
            ctx.moveTo(0, y);
            ctx.lineTo(width, y);
            ctx.stroke();
        }
        ctx.restore();
    }

    const texture = new THREE.CanvasTexture(canvas);
    texture.colorSpace = THREE.SRGBColorSpace;
    return texture;
}

function buildMatGroup(THREE, track) {
    const group = new THREE.Group();
    const octagonTurn = Math.PI / 8;

    // Slightly wider lower slab suggests a chamfered competition plinth
    const lowerGeo = new THREE.CylinderGeometry(2.14, 2.22, 0.1, 8, 1);
    const lowerMat = new THREE.MeshStandardMaterial({
        color: COLORS.matBase,
        roughness: 0.82,
        metalness: 0.08,
        transparent: true,
        opacity: 1
    });
    const lowerMesh = new THREE.Mesh(lowerGeo, lowerMat);
    lowerMesh.position.y = -0.095;
    lowerMesh.rotation.y = octagonTurn;
    lowerMesh.renderOrder = 0;
    group.add(lowerMesh);

    // Main octagonal mat slab
    const mainGeo = new THREE.CylinderGeometry(2.04, 2.11, 0.095, 8, 1);
    const mainMat = new THREE.MeshStandardMaterial({
        color: COLORS.matMain,
        roughness: 0.72,
        metalness: 0.05,
        transparent: true,
        opacity: 1
    });
    const mainMesh = new THREE.Mesh(mainGeo, mainMat);
    mainMesh.rotation.y = octagonTurn;
    mainMesh.renderOrder = 1;
    group.add(mainMesh);

    // Subtle edge definition along the octagonal bevel
    const edgeGeo = new THREE.EdgesGeometry(mainGeo, 20);
    const edgeMat = new THREE.LineBasicMaterial({
        color: COLORS.ringLines,
        transparent: true,
        opacity: 0.22
    });
    const edgeLines = new THREE.LineSegments(edgeGeo, edgeMat);
    edgeLines.rotation.y = octagonTurn;
    edgeLines.renderOrder = 3;
    group.add(edgeLines);

    // Slightly lighter inner competition area
    const innerGeo = new THREE.CylinderGeometry(1.42, 1.44, 0.012, 8, 1);
    const innerMat = new THREE.MeshStandardMaterial({
        color: COLORS.matInner,
        roughness: 0.76,
        metalness: 0.04,
        transparent: true,
        opacity: 1
    });
    const innerMesh = new THREE.Mesh(innerGeo, innerMat);
    innerMesh.position.y = 0.052;
    innerMesh.rotation.y = octagonTurn;
    innerMesh.renderOrder = 2;
    group.add(innerMesh);

    // Two thin concentric ring lines and subtle centre mark
    const outerRingMat = new THREE.LineBasicMaterial({
        color: COLORS.ringLines,
        transparent: true,
        opacity: 0.56
    });
    const innerRingMat = new THREE.LineBasicMaterial({
        color: COLORS.ringLines,
        transparent: true,
        opacity: 0.36
    });
    const markMat = new THREE.LineBasicMaterial({
        color: COLORS.ringLines,
        transparent: true,
        opacity: 0.42
    });

    const outerRing = createCircleLoop(THREE, 1.6, 0.062, 72, outerRingMat);
    outerRing.renderOrder = 3;
    const innerRing = createCircleLoop(THREE, 0.98, 0.062, 64, innerRingMat);
    innerRing.renderOrder = 3;
    const centerMark = createCenterMark(THREE, 0.063, markMat);
    group.add(outerRing, innerRing, centerMark);

    // Opposite Blue and Red corner markers positioned symmetrically for the 3/4 view
    const cornerHaloMat = new THREE.LineBasicMaterial({
        color: COLORS.ringLines,
        transparent: true,
        opacity: 0.34
    });
    const blueCorner = createCornerMarker(THREE, COLORS.cornerBlue, -1.24, 0.062, 0.52, cornerHaloMat, track);
    const redCorner = createCornerMarker(THREE, COLORS.cornerRed, 1.24, 0.062, -0.52, cornerHaloMat, track);
    group.add(blueCorner, redCorner);

    // Soft fake contact shadow plane beneath the floating ribbon
    const shadowTex = createContactShadowTexture(THREE);
    const shadowGeo = new THREE.PlaneGeometry(3.25, 2.35);
    const shadowMat = new THREE.MeshBasicMaterial({
        map: shadowTex,
        transparent: true,
        depthWrite: false,
        opacity: 0
    });
    const shadowMesh = new THREE.Mesh(shadowGeo, shadowMat);
    shadowMesh.rotation.x = -Math.PI / 2;
    shadowMesh.rotation.z = -0.18;
    shadowMesh.position.set(-0.06, 0.06, 0.14);
    shadowMesh.renderOrder = 5;
    group.add(shadowMesh);

    track.geometries.push(
        lowerGeo,
        mainGeo,
        edgeGeo,
        innerGeo,
        outerRing.geometry,
        innerRing.geometry,
        shadowGeo
    );
    centerMark.traverse((child) => {
        if (child.geometry) {
            track.geometries.push(child.geometry);
        }
    });
    track.materials.push(
        lowerMat,
        mainMat,
        edgeMat,
        innerMat,
        outerRingMat,
        innerRingMat,
        markMat,
        cornerHaloMat,
        shadowMat
    );
    track.textures.push(shadowTex);
    track.fadeMaterials.push(
        { material: lowerMat, targetOpacity: 1, becomesOpaque: true },
        { material: mainMat, targetOpacity: 1, becomesOpaque: true },
        { material: innerMat, targetOpacity: 1, becomesOpaque: true },
        { material: edgeMat, targetOpacity: 0.22, becomesOpaque: false },
        { material: outerRingMat, targetOpacity: 0.56, becomesOpaque: false },
        { material: innerRingMat, targetOpacity: 0.36, becomesOpaque: false },
        { material: markMat, targetOpacity: 0.42, becomesOpaque: false },
        { material: cornerHaloMat, targetOpacity: 0.34, becomesOpaque: false }
    );

    return { group, shadowMesh, shadowMat };
}

function buildBeltRibbon(THREE, maxAnisotropy, track) {
    // Graceful open loop / soft S hovering above the mat with two hanging ends
    const controlPoints = [
        new THREE.Vector3(-1.46, 0.34, 0.48),
        new THREE.Vector3(-1.12, 0.78, 0.36),
        new THREE.Vector3(-0.54, 1.22, -0.06),
        new THREE.Vector3(0.18, 1.3, -0.44),
        new THREE.Vector3(0.86, 1.06, -0.22),
        new THREE.Vector3(1.16, 0.74, 0.32),
        new THREE.Vector3(0.8, 0.52, 0.68),
        new THREE.Vector3(0.32, 0.3, 0.76)
    ];

    const curve = new THREE.CatmullRomCurve3(controlPoints, false, "centripetal", 0.5);
    const sampled = curve.getSpacedPoints(RIBBON_TABLE_STEPS);
    const tablePos = new Float32Array((RIBBON_TABLE_STEPS + 1) * 3);
    for (let i = 0; i <= RIBBON_TABLE_STEPS; i++) {
        tablePos[i * 3] = sampled[i].x;
        tablePos[i * 3 + 1] = sampled[i].y;
        tablePos[i * 3 + 2] = sampled[i].z;
    }

    const ringCount = RIBBON_SEGMENTS + 1;
    const vertexCount = ringCount * RIBBON_CROSS_POINTS;
    const positions = new Float32Array(vertexCount * 3);
    const normals = new Float32Array(vertexCount * 3);
    const uvs = new Float32Array(vertexCount * 2);
    const curCenter = new Float32Array(ringCount * 3);

    const indices = new Uint16Array(RIBBON_SEGMENTS * (RIBBON_CROSS_POINTS - 1) * 6);
    let idxOffset = 0;
    for (let i = 0; i < RIBBON_SEGMENTS; i++) {
        const rowA = i * RIBBON_CROSS_POINTS;
        const rowB = (i + 1) * RIBBON_CROSS_POINTS;
        for (let j = 0; j < RIBBON_CROSS_POINTS - 1; j++) {
            const a = rowA + j;
            const b = rowB + j;
            const c = rowB + j + 1;
            const d = rowA + j + 1;
            // Winding aligns geometric front face with the crowned +N normal
            indices[idxOffset++] = a;
            indices[idxOffset++] = d;
            indices[idxOffset++] = b;
            indices[idxOffset++] = d;
            indices[idxOffset++] = c;
            indices[idxOffset++] = b;
        }
    }

    for (let i = 0; i < ringCount; i++) {
        const u = i / RIBBON_SEGMENTS;
        for (let j = 0; j < RIBBON_CROSS_POINTS; j++) {
            const uvIndex = (i * RIBBON_CROSS_POINTS + j) * 2;
            uvs[uvIndex] = u;
            uvs[uvIndex + 1] = RIBBON_V_COORDS[j];
        }
    }

    const geometry = new THREE.BufferGeometry();
    const posAttr = new THREE.BufferAttribute(positions, 3);
    const normalAttr = new THREE.BufferAttribute(normals, 3);
    const uvAttr = new THREE.BufferAttribute(uvs, 2);
    geometry.setAttribute("position", posAttr);
    geometry.setAttribute("normal", normalAttr);
    geometry.setAttribute("uv", uvAttr);
    geometry.setIndex(new THREE.BufferAttribute(indices, 1));

    const texture = createRibbonTexture(THREE);
    texture.anisotropy = Math.min(4, maxAnisotropy);

    const material = new THREE.MeshStandardMaterial({
        map: texture,
        roughness: 0.76,
        metalness: 0.04,
        side: THREE.DoubleSide,
        transparent: true,
        opacity: 1
    });

    const mesh = new THREE.Mesh(geometry, material);
    mesh.frustumCulled = false;
    mesh.renderOrder = 6;

    track.geometries.push(geometry);
    track.materials.push(material);
    track.textures.push(texture);

    let lastUnfurl = -1;

    function update(simTime, unfurl) {
        const updateUvs = unfurl !== lastUnfurl;
        lastUnfurl = unfurl;

        const introLift = (1 - unfurl) * -0.1;

        for (let i = 0; i < ringCount; i++) {
            const uNorm = i / RIBBON_SEGMENTS;
            const uCurve = uNorm * unfurl;
            const f = uCurve * RIBBON_TABLE_STEPS;
            const i0 = Math.floor(f);
            const i1 = i0 < RIBBON_TABLE_STEPS ? i0 + 1 : RIBBON_TABLE_STEPS;
            const frac = f - i0;

            const p0 = i0 * 3;
            const p1 = i1 * 3;
            const bx = tablePos[p0] + (tablePos[p1] - tablePos[p0]) * frac;
            const by = tablePos[p0 + 1] + (tablePos[p1 + 1] - tablePos[p0 + 1]) * frac;
            const bz = tablePos[p0 + 2] + (tablePos[p1 + 2] - tablePos[p0 + 2]) * frac;

            // Gentle slow-motion undulation along the suspended belt
            const env = 0.45 + 0.55 * Math.sin(uCurve * Math.PI * 0.9 + 0.15);
            const waveY =
                (0.046 * Math.sin(uCurve * 4.5 - simTime * 0.58) +
                    0.02 * Math.sin(uCurve * 7.6 + simTime * 0.34)) *
                env;
            const waveX = 0.024 * Math.sin(uCurve * 3.3 - simTime * 0.42) * env;
            const waveZ = 0.03 * Math.cos(uCurve * 3.7 - simTime * 0.48) * env;

            curCenter[i * 3] = bx + waveX;
            curCenter[i * 3 + 1] = by + waveY + introLift;
            curCenter[i * 3 + 2] = bz + waveZ;
        }

        for (let i = 0; i < ringCount; i++) {
            const iPrev = i > 0 ? i - 1 : 0;
            const iNext = i < RIBBON_SEGMENTS ? i + 1 : RIBBON_SEGMENTS;
            let tx = curCenter[iNext * 3] - curCenter[iPrev * 3];
            let ty = curCenter[iNext * 3 + 1] - curCenter[iPrev * 3 + 1];
            let tz = curCenter[iNext * 3 + 2] - curCenter[iPrev * 3 + 2];
            const tLen = Math.hypot(tx, ty, tz) || 1;
            tx /= tLen;
            ty /= tLen;
            tz /= tLen;

            // Stable reference-up frame: side = normalize(T x worldUp)
            let sx = -tz;
            let sz = tx;
            const sLen = Math.hypot(sx, sz);
            if (sLen < 1e-5) {
                sx = 1;
                sz = 0;
            } else {
                sx /= sLen;
                sz /= sLen;
            }

            let ux = -sz * ty;
            let uy = sz * tx - sx * tz;
            let uz = sx * ty;
            const uLen = Math.hypot(ux, uy, uz) || 1;
            ux /= uLen;
            uy /= uLen;
            uz /= uLen;

            const uCurve = (i / RIBBON_SEGMENTS) * unfurl;
            const twist =
                0.5 +
                0.44 * Math.sin(uCurve * Math.PI * 1.45 - 0.35) +
                0.055 * Math.sin(uCurve * 3.1 - simTime * 0.46);
            const ct = Math.cos(twist);
            const st = Math.sin(twist);

            const wx = sx * ct + ux * st;
            const wy = uy * st;
            const wz = sz * ct + uz * st;

            const nx = ux * ct - sx * st;
            const ny = uy * ct;
            const nz = uz * ct - sz * st;

            const cx = curCenter[i * 3];
            const cy = curCenter[i * 3 + 1];
            const cz = curCenter[i * 3 + 2];

            // Subtle hem taper right at the belt tips
            const tipDist = Math.min(uCurve, 1 - uCurve);
            const widthScale = tipDist < 0.025 ? 0.94 + (tipDist / 0.025) * 0.06 : 1;
            const width = RIBBON_WIDTH * widthScale;

            for (let j = 0; j < RIBBON_CROSS_POINTS; j++) {
                const vIdx = i * RIBBON_CROSS_POINTS + j;
                const wo = RIBBON_W_OFFSETS[j] * width;
                const no = RIBBON_N_OFFSETS[j];
                positions[vIdx * 3] = cx + wx * wo + nx * no;
                positions[vIdx * 3 + 1] = cy + wy * wo + ny * no;
                positions[vIdx * 3 + 2] = cz + wz * wo + nz * no;

                if (updateUvs) {
                    uvs[vIdx * 2] = uCurve;
                }
            }
        }

        posAttr.needsUpdate = true;
        if (updateUvs) {
            uvAttr.needsUpdate = true;
        }
        geometry.computeVertexNormals();
    }

    return { mesh, material, update };
}

function createMotionToggleButton() {
    const button = document.createElement("button");
    button.type = "button";
    button.className = "home-hero__motion-toggle";
    button.setAttribute("aria-pressed", "false");

    const icon = document.createElement("i");
    icon.className = "bi bi-pause";
    icon.setAttribute("aria-hidden", "true");

    const label = document.createElement("span");
    label.textContent = "Tạm dừng chuyển động";

    button.append(icon, label);

    function setPaused(paused) {
        button.setAttribute("aria-pressed", paused ? "true" : "false");
        icon.className = paused ? "bi bi-play" : "bi bi-pause";
        label.textContent = paused ? "Tiếp tục chuyển động" : "Tạm dừng chuyển động";
    }

    return { button, setPaused };
}

async function initHero3D(stage, forced) {
    if (!passesEnvironmentChecks(stage, forced)) {
        return;
    }

    let THREE;
    try {
        THREE = await import(stage.dataset.threeSrc);
    } catch (err) {
        logInfoOnce("Could not load 3D module; keeping static hero image.", err);
        return;
    }

    // Re-check viewport and reduced motion after async import
    if (!stage.isConnected || !passesEnvironmentChecks(stage, forced)) {
        return;
    }

    const canvas = document.createElement("canvas");
    canvas.className = "home-hero__canvas";
    canvas.setAttribute("aria-hidden", "true");

    let renderer;
    try {
        renderer = new THREE.WebGLRenderer({
            canvas,
            alpha: true,
            antialias: true,
            powerPreference: "high-performance",
            failIfMajorPerformanceCaveat: !forced
        });
    } catch (err) {
        logInfoOnce("WebGL2 renderer initialization failed; keeping static hero image.", err);
        return;
    }

    const track = {
        geometries: [],
        materials: [],
        textures: [],
        fadeMaterials: []
    };

    let motionControl;
    let scene;
    let camera;
    let matRig;
    let ribbon;
    const baseMatY = -0.52;

    try {
        renderer.setClearColor(0x000000, 0);
        renderer.outputColorSpace = THREE.SRGBColorSpace;
        renderer.toneMapping = THREE.ACESFilmicToneMapping;
        renderer.toneMappingExposure = 1.06;

        scene = new THREE.Scene();
        scene.fog = new THREE.Fog(COLORS.fog, 10, 20);

        camera = new THREE.PerspectiveCamera(34, 4 / 3, 0.1, 36);

        // Calm three-point lighting: cool hemisphere fill, soft key directional, warm gold rim
        const hemiLight = new THREE.HemisphereLight(COLORS.fillCool, COLORS.hemiGround, 1.18);
        scene.add(hemiLight);

        const keyLight = new THREE.DirectionalLight(COLORS.keyLight, 1.48);
        keyLight.position.set(-3.2, 5.4, 3.8);
        scene.add(keyLight);

        const rimLight = new THREE.PointLight(COLORS.rimWarm, 15, 13, 1.5);
        rimLight.position.set(2.9, 2.35, -2.5);
        scene.add(rimLight);

        matRig = buildMatGroup(THREE, track);
        matRig.group.position.y = baseMatY;
        scene.add(matRig.group);

        ribbon = buildBeltRibbon(THREE, renderer.capabilities.getMaxAnisotropy(), track);
        matRig.group.add(ribbon.mesh);

        motionControl = createMotionToggleButton();
    } catch (err) {
        logInfoOnce("Could not build 3D hero scene; keeping static hero image.", err);
        for (let i = 0; i < track.geometries.length; i++) {
            track.geometries[i].dispose();
        }
        for (let i = 0; i < track.materials.length; i++) {
            track.materials[i].dispose();
        }
        for (let i = 0; i < track.textures.length; i++) {
            track.textures[i].dispose();
        }
        renderer.dispose();
        return;
    }

    const heroSection = stage.closest(".home-hero") || stage;
    const desktopMql = window.matchMedia(DESKTOP_QUERY);
    const reducedMql = window.matchMedia(REDUCED_MOTION_QUERY);

    const baseAzimuth = THREE.MathUtils.degToRad(26);
    const baseElevation = THREE.MathUtils.degToRad(21);
    const maxSwayRad = THREE.MathUtils.degToRad(5.5);
    const maxParallaxX = THREE.MathUtils.degToRad(3);
    const maxParallaxY = THREE.MathUtils.degToRad(2.2);

    const lookTarget = new THREE.Vector3(0, 0.12, 0);

    let disposed = false;
    let rafId = 0;
    let isHeroVisible = true;
    let isTabHidden = document.hidden;
    let isUserPaused = false;

    let simTime = 0;
    let lastFrameMs = null;
    let lastWidth = 0;
    let lastHeight = 0;
    let lastDpr = 0;
    let targetPointerX = 0;
    let targetPointerY = 0;
    let currentPointerX = 0;
    let currentPointerY = 0;
    let targetScrollLift = 0;
    let currentScrollLift = 0;

    let fpsFrames = 0;
    let fpsElapsed = 0;
    let fpsCheckDone = forced;

    function updateSize() {
        if (disposed) {
            return;
        }
        const rect = canvas.getBoundingClientRect();
        const width = Math.max(1, Math.round(rect.width));
        const height = Math.max(1, Math.round(rect.height));
        const dpr = Math.min(window.devicePixelRatio || 1, MAX_DPR);
        if (width === lastWidth && height === lastHeight && dpr === lastDpr) {
            return;
        }
        lastWidth = width;
        lastHeight = height;
        lastDpr = dpr;
        renderer.setPixelRatio(dpr);
        renderer.setSize(width, height, false);
        camera.aspect = width / height;
        camera.updateProjectionMatrix();
    }

    function updateScrollTarget() {
        const rect = heroSection.getBoundingClientRect();
        const height = Math.max(1, rect.height);
        targetScrollLift = THREE.MathUtils.clamp(-rect.top / height, 0, 1);
    }

    function applySceneState(dt) {
        const introRaw = THREE.MathUtils.clamp(simTime / INTRO_DURATION, 0, 1);
        const introEased = easeOutCubic(introRaw);

        // Mat rises gently and switches solid slabs back to opaque once fade completes
        const matFadeProgress = THREE.MathUtils.clamp(simTime / 0.9, 0, 1);
        const matOpacityFactor = 0.35 + 0.65 * easeOutCubic(matFadeProgress);
        const matSettled = matFadeProgress >= 1;
        for (let i = 0; i < track.fadeMaterials.length; i++) {
            const entry = track.fadeMaterials[i];
            entry.material.opacity = entry.targetOpacity * matOpacityFactor;
            if (entry.becomesOpaque && entry.material.transparent === matSettled) {
                entry.material.transparent = !matSettled;
            }
        }
        matRig.group.position.y = baseMatY - (1 - introEased) * 0.2;

        // Ribbon unfurls from 16% to full length over the 1.6s intro
        const unfurl = 0.16 + 0.84 * introEased;
        const ribbonFadeProgress = THREE.MathUtils.clamp(simTime / 0.75, 0, 1);
        ribbon.material.opacity = 0.25 + 0.75 * easeOutCubic(ribbonFadeProgress);
        if (ribbonFadeProgress >= 1 && ribbon.material.transparent) {
            ribbon.material.transparent = false;
        }
        ribbon.update(simTime, unfurl);

        // Contact shadow fades in with the ribbon and breathes subtly
        matRig.shadowMat.opacity = 0.82 * introEased;
        const shadowBreath = 1 + 0.025 * Math.sin(simTime * 0.58);
        matRig.shadowMesh.scale.set(shadowBreath, shadowBreath, 1);

        // Smooth pointer parallax and scroll lift damping
        if (dt > 0) {
            currentPointerX = THREE.MathUtils.damp(currentPointerX, targetPointerX, 3.2, dt);
            currentPointerY = THREE.MathUtils.damp(currentPointerY, targetPointerY, 3.2, dt);
            currentScrollLift = THREE.MathUtils.damp(currentScrollLift, targetScrollLift, 4, dt);
        }

        const swayBlend = introEased;
        const swayAzimuth = maxSwayRad * Math.sin((simTime * Math.PI * 2) / SWAY_PERIOD) * swayBlend;
        const swayElevation = THREE.MathUtils.degToRad(0.9) * Math.sin((simTime * Math.PI * 2) / 22) * swayBlend;

        const radius = 8.9 - 0.7 * introEased;
        const introAzimuthOffset = THREE.MathUtils.degToRad(-4.5) * (1 - introEased);
        const introElevationOffset = THREE.MathUtils.degToRad(-2.5) * (1 - introEased);

        const azimuth = baseAzimuth + introAzimuthOffset + swayAzimuth + currentPointerX * maxParallaxX;
        const elevation = baseElevation + introElevationOffset + swayElevation - currentPointerY * maxParallaxY;

        const cosElev = Math.cos(elevation);
        const scrollCameraY = currentScrollLift * 0.36;
        const scrollLookY = currentScrollLift * 0.12;

        lookTarget.set(0, 0.12 + scrollLookY, 0);
        camera.position.set(
            Math.sin(azimuth) * cosElev * radius,
            lookTarget.y + Math.sin(elevation) * radius + scrollCameraY,
            Math.cos(azimuth) * cosElev * radius
        );
        camera.lookAt(lookTarget);
    }

    function shouldAnimate() {
        return !disposed && isHeroVisible && !isTabHidden && !isUserPaused;
    }

    function stopLoop() {
        if (rafId !== 0) {
            window.cancelAnimationFrame(rafId);
            rafId = 0;
        }
        lastFrameMs = null;
    }

    function tick(nowMs) {
        rafId = 0;
        if (!shouldAnimate()) {
            return;
        }

        let rawDt = 0;
        if (lastFrameMs !== null) {
            rawDt = (nowMs - lastFrameMs) / 1000;
        }
        lastFrameMs = nowMs;

        // Measure first 90 post-intro frames (skip the first frame after any pause/resume)
        if (!fpsCheckDone && simTime >= INTRO_DURATION && rawDt > 0) {
            fpsFrames += 1;
            fpsElapsed += rawDt;
            if (fpsFrames >= FPS_SAMPLE_FRAMES) {
                fpsCheckDone = true;
                const avgFps = fpsElapsed > 0 ? fpsFrames / fpsElapsed : MIN_AVERAGE_FPS;
                if (avgFps < MIN_AVERAGE_FPS) {
                    logInfoOnce(`Hero 3D averaged ${avgFps.toFixed(1)} fps; falling back to static image.`);
                    dispose();
                    return;
                }
            }
        }

        const dt = Math.min(Math.max(rawDt, 0), 0.05);
        simTime += dt;

        applySceneState(dt);
        renderer.render(scene, camera);

        if (shouldAnimate()) {
            rafId = window.requestAnimationFrame(tick);
        }
    }

    function startLoop() {
        if (rafId === 0 && shouldAnimate()) {
            lastFrameMs = null;
            rafId = window.requestAnimationFrame(tick);
        }
    }

    function onVisibilityChange() {
        isTabHidden = document.hidden;
        if (isTabHidden) {
            stopLoop();
        } else {
            startLoop();
        }
    }

    function onPointerMove(event) {
        const vw = window.innerWidth || 1;
        const vh = window.innerHeight || 1;
        targetPointerX = THREE.MathUtils.clamp((event.clientX / vw) * 2 - 1, -1, 1);
        targetPointerY = THREE.MathUtils.clamp((event.clientY / vh) * 2 - 1, -1, 1);
    }

    function onPointerLeave() {
        targetPointerX = 0;
        targetPointerY = 0;
    }

    function onScroll() {
        updateScrollTarget();
    }

    function onContextLost(event) {
        event.preventDefault();
        logInfoOnce("WebGL context lost; restoring static hero image.");
        dispose();
    }

    function onDesktopChange(event) {
        if (!event.matches) {
            dispose();
        }
    }

    function onReducedMotionChange(event) {
        if (event.matches) {
            dispose();
        }
    }

    function onToggleMotion() {
        isUserPaused = !isUserPaused;
        motionControl.setPaused(isUserPaused);
        if (isUserPaused) {
            stopLoop();
        } else {
            startLoop();
        }
    }

    const resizeObserver = typeof ResizeObserver === "function"
        ? new ResizeObserver(() => {
            if (disposed) {
                return;
            }
            if (!desktopMql.matches) {
                dispose();
                return;
            }
            updateSize();
            if (!shouldAnimate()) {
                renderer.render(scene, camera);
            }
        })
        : null;

    const intersectionObserver = typeof IntersectionObserver === "function"
        ? new IntersectionObserver((entries) => {
            const entry = entries[0];
            if (!entry) {
                return;
            }
            isHeroVisible = entry.isIntersecting;
            if (isHeroVisible) {
                startLoop();
            } else {
                stopLoop();
            }
        }, { threshold: 0.01 })
        : null;

    function dispose() {
        if (disposed) {
            return;
        }
        disposed = true;
        stopLoop();

        resizeObserver?.disconnect();
        intersectionObserver?.disconnect();

        document.removeEventListener("visibilitychange", onVisibilityChange);
        window.removeEventListener("pointermove", onPointerMove);
        document.documentElement.removeEventListener("pointerleave", onPointerLeave);
        window.removeEventListener("scroll", onScroll);
        canvas.removeEventListener("webglcontextlost", onContextLost);
        motionControl.button.removeEventListener("click", onToggleMotion);
        desktopMql.removeEventListener("change", onDesktopChange);
        reducedMql.removeEventListener("change", onReducedMotionChange);

        stage.classList.remove("is-3d");
        canvas.remove();
        motionControl.button.remove();

        for (let i = 0; i < track.geometries.length; i++) {
            track.geometries[i].dispose();
        }
        for (let i = 0; i < track.materials.length; i++) {
            track.materials[i].dispose();
        }
        for (let i = 0; i < track.textures.length; i++) {
            track.textures[i].dispose();
        }
        renderer.dispose();
    }

    // Mount DOM elements, render the first frame, then crossfade into 3D mode
    stage.append(canvas, motionControl.button);

    resizeObserver?.observe(canvas);
    intersectionObserver?.observe(heroSection);
    document.addEventListener("visibilitychange", onVisibilityChange);
    window.addEventListener("pointermove", onPointerMove, { passive: true });
    document.documentElement.addEventListener("pointerleave", onPointerLeave);
    window.addEventListener("scroll", onScroll, { passive: true });
    canvas.addEventListener("webglcontextlost", onContextLost);
    motionControl.button.addEventListener("click", onToggleMotion);
    desktopMql.addEventListener("change", onDesktopChange);
    reducedMql.addEventListener("change", onReducedMotionChange);

    try {
        updateSize();
        updateScrollTarget();
        currentScrollLift = targetScrollLift;
        applySceneState(0);
        renderer.render(scene, camera);
    } catch (err) {
        logInfoOnce("First 3D frame failed; keeping static hero image.", err);
        dispose();
        return;
    }

    // Force a layout read so the 600ms opacity transition starts from opacity: 0
    void canvas.offsetWidth;
    stage.classList.add("is-3d");
    startLoop();
}

function scheduleInit() {
    const stage = document.getElementById("heroStage");
    const forced = isForcedMode();
    if (!passesEnvironmentChecks(stage, forced)) {
        return;
    }

    const start = () => {
        initHero3D(stage, forced).catch((err) => {
            logInfoOnce("Unexpected error starting 3D hero; keeping static image.", err);
        });
    };

    if (typeof window.requestIdleCallback === "function") {
        window.requestIdleCallback(start, { timeout: 1500 });
    } else {
        window.setTimeout(start, 120);
    }
}

if (document.readyState === "complete") {
    scheduleInit();
} else {
    window.addEventListener("load", scheduleInit, { once: true });
}
