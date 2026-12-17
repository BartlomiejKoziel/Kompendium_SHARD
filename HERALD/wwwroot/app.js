// TRUTHWATCHER // Logika Panelu Mistrza Gry (Vanilla JS)

let currentPhase = "WaitingForArm";
let lastPreflight = [];
let preflightRunning = false;
let wizardStep = 1;
let chosenFile = "";
let lastAiPuzzle = { type: "", nums: [], correct: 0 };
let lastAiStreak = 0;

// Inicjalizacja po załadowaniu strony
document.addEventListener("DOMContentLoaded", () => {
    const saved = sessionStorage.getItem("tw_scenario");
    if (saved) {
        chosenFile = saved;
    }

    loadScenarios();
    showStep(1);
    pollState();
    setInterval(pollState, 1000);

    document.getElementById("btn-goto-preflight").addEventListener("click", goToPreflight);
    document.getElementById("btn-back-select").addEventListener("click", () => showStep(1));
    document.getElementById("btn-arm-session").addEventListener("click", armSession);
    document.getElementById("btn-preflight").addEventListener("click", startPreflight);
    document.getElementById("btn-trigger").addEventListener("click", triggerIncident);
    document.getElementById("btn-repair").addEventListener("click", repairIncident);
    document.getElementById("btn-quick-repair").addEventListener("click", repairIncident);
    document.getElementById("btn-send-chat").addEventListener("click", sendChat);

    document.querySelectorAll(".btn-detect-com").forEach(btn => {
        btn.addEventListener("click", detectGateway);
    });
    document.querySelectorAll(".btn-connect-com").forEach(btn => {
        btn.addEventListener("click", connectSelectedCom);
    });

    document.getElementById("input-chat").addEventListener("keydown", (e) => {
        if (e.key === "Enter") {
            sendChat();
        }
    });

    const inputSender = document.getElementById("input-sender");
    if (inputSender) {
        inputSender.addEventListener("input", (e) => {
            e.target.value = e.target.value.toUpperCase();
        });
    }
});

function showStep(n) {
    wizardStep = n;
    document.getElementById("view-select").hidden = n !== 1;
    document.getElementById("view-preflight").hidden = n !== 2;
    document.getElementById("view-game").hidden = n !== 3;

    for (let i = 1; i <= 3; i++) {
        const pill = document.getElementById("pill-" + i);
        pill.className = "step-pill";
        if (i < n) pill.classList.add("done");
        if (i === n) pill.classList.add("active");
    }

    const fileLabel = document.getElementById("txt-chosen-file");
    if (fileLabel) {
        fileLabel.textContent = chosenFile || "—";
    }
}

function goToPreflight() {
    const select = document.getElementById("select-scenario");
    const fileName = select.value;
    const feedback = document.getElementById("arm-feedback");

    if (!fileName) {
        feedback.textContent = "Wybierz plik scenariusza.";
        feedback.style.color = "#ffb4ab";
        return;
    }

    chosenFile = fileName;
    sessionStorage.setItem("tw_scenario", fileName);
    feedback.textContent = "";
    showStep(2);
}

// Pobranie listy dostępnych scenariuszy
async function loadScenarios() {
    try {
        const res = await fetch("/api/scenarios");
        if (!res.ok) return;
        const data = await res.json();

        const select = document.getElementById("select-scenario");
        select.innerHTML = "";

        if (data.files && data.files.length > 0) {
            data.files.forEach(file => {
                const opt = document.createElement("option");
                opt.value = file;
                opt.textContent = file;
                if (file === chosenFile) {
                    opt.selected = true;
                }
                select.appendChild(opt);
            });
        } else {
            select.innerHTML = '<option value="">Brak plików scenariuszy w folderze</option>';
        }
    } catch (err) {
        console.error("Błąd pobierania scenariuszy:", err);
    }
}

// Główna pętla odpytywania stanu gry
async function pollState() {
    try {
        const res = await fetch("/api/state");
        if (!res.ok) return;
        const state = await res.json();

        updateHeader(state);
        updateSerialUi(state);
        updateIncidentBanner(state);
        updateVitals(state);
        updateModules(state.modulesStates, state);
        updatePreflight(state);
        updateChat(state.chatHistory);
        updateLogs(state.gameLogs);
        syncWizardFromState(state);
    } catch (err) {
        const badgePhase = document.getElementById("badge-phase");
        badgePhase.textContent = "ROZŁĄCZONO Z HERALD";
        badgePhase.className = "status-badge badge-red";
    }
}

// Po uzbrojeniu / w misji zawsze pulpit; przed uzbrojeniem nie cofamy z kroku 2
function syncWizardFromState(state) {
    if (state.phase === "Armed" || state.phase === "Mission" || state.phase === "Paused") {
        if (state.scenarioFile) {
            chosenFile = state.scenarioFile;
            sessionStorage.setItem("tw_scenario", chosenFile);
        }
        if (wizardStep !== 3) {
            showStep(3);
        }
        const live = document.getElementById("txt-scenario-live");
        if (live) {
            live.textContent = "Scenariusz: " + (state.scenarioFile || chosenFile || "—");
        }
    }
}

function updateHeader(state) {
    currentPhase = state.phase;

    const badgePhase = document.getElementById("badge-phase");
    if (state.phase === "WaitingForArm") {
        badgePhase.textContent = "OCZEKIWANIE NA UZBROJENIE";
        badgePhase.className = "status-badge badge-amber";
    } else if (state.phase === "Armed") {
        badgePhase.textContent = "UZBROJONA — CZEKA NA KLUCZYK M01";
        badgePhase.className = "status-badge badge-blue";
    } else if (state.phase === "Mission") {
        if (state.gameOver) {
            badgePhase.textContent = "GAME OVER";
            badgePhase.className = "status-badge badge-red";
        } else {
            badgePhase.textContent = "MISJA W TOKU";
            badgePhase.className = "status-badge badge-green";
        }
    } else if (state.phase === "Paused") {
        badgePhase.textContent = "MISJA WSTRZYMANA (BRAK KLUCZA)";
        badgePhase.className = "status-badge badge-amber";
    }

    const badgeUsb = document.getElementById("badge-usb");
    if (state.usbConnected) {
        badgeUsb.textContent = "USB: " + (state.usbPort || "POŁĄCZONO");
        badgeUsb.className = "status-badge badge-green";
    } else {
        badgeUsb.textContent = "USB: BRAK";
        badgeUsb.className = "status-badge badge-red";
    }

    const btnArm = document.getElementById("btn-arm-session");
    const btnTrigger = document.getElementById("btn-trigger");
    const btnRepair = document.getElementById("btn-repair");
    const btnPre = document.getElementById("btn-preflight");

    btnArm.disabled = (state.phase === "Mission" || state.phase === "Paused" || state.gameOver);
    btnTrigger.disabled = (state.phase !== "Mission" || state.gameOver || (state.currentIncident != null));
    btnRepair.disabled = (!state.currentIncident);
    if (btnPre) {
        btnPre.disabled = !!state.isPreflightRunning || state.phase === "Mission" || state.phase === "Paused" || !!state.gameOver;
    }
}

function hpClass(percent, inAlarm) {
    let cls = "hp-fill";
    if (percent <= 0) cls += " dead";
    else if (percent <= 20) cls += " crit";
    else if (percent <= 50) cls += " warn";
    if (inAlarm) cls += " alarm";
    return cls;
}

// Paski kadłuba i podsystemów — te same liczby co na mostku
function updateVitals(state) {
    const hull = typeof state.hullHp === "number" ? state.hullHp : 100;
    const hullLabel = document.getElementById("hp-hull-label");
    const hullVal = document.getElementById("hp-hull-val");
    const hullFill = document.getElementById("hp-hull-fill");
    if (!hullLabel) return;

    hullLabel.textContent = state.hullLabel || "KADŁUB";
    hullVal.textContent = hull + "%";
    hullFill.style.width = Math.max(0, Math.min(100, hull)) + "%";
    hullFill.className = hpClass(hull, false);

    const hullFloor = document.getElementById("hp-hull-floor");
    if (hullFloor) {
        if (state.hullFloorHp != null && state.hullFloorHp !== undefined) {
            const left = Math.max(0, Math.min(100, Number(state.hullFloorHp)));
            hullFloor.style.left = left + "%";
            hullFloor.classList.add("on");
        } else {
            hullFloor.classList.remove("on");
        }
    }

    const box = document.getElementById("hp-subs");
    const list = state.subsystems || [];
    if (list.length === 0) {
        box.innerHTML = "<p class=\"hint\">Paski podsystemów pojawią się po uzbrojeniu.</p>";
        return;
    }

    let html = "";
    list.forEach(s => {
        const hp = typeof s.hp === "number" ? s.hp : 0;
        const alarm = s.inAlarm ? " · AWARIA" : "";
        let floorHtml = "";
        if (s.floorHp != null && s.floorHp !== undefined) {
            const left = Math.max(0, Math.min(100, Number(s.floorHp)));
            floorHtml = `<div class="hp-floor on" style="left:${left}%;"></div>`;
        }
        html += `<div class="hp-block">
            <div class="hp-head">
                <span>${escapeHtml(s.label || s.stationId)}</span>
                <span>${hp}%${alarm}</span>
            </div>
            <div class="hp-track"><div class="${hpClass(hp, !!s.inAlarm)}" style="width:${Math.max(0, Math.min(100, hp))}%;"></div>${floorHtml}</div>
        </div>`;
    });
    box.innerHTML = html;
}

function updateIncidentBanner(state) {
    const banner = document.getElementById("incident-banner");
    if (!banner) return;

    const nextEl = document.getElementById("txt-next-inc");
    if (nextEl) {
        if (state.phase === "Mission" && !state.currentIncident && !state.gameOver) {
            nextEl.textContent = (state.secondsToNextIncident || 0) + "s";
        } else {
            nextEl.textContent = "—";
        }
    }

    if (state.currentIncident && state.currentIncident.alarmTitle) {
        banner.style.display = "block";
        document.getElementById("incident-title").textContent = state.currentIncident.alarmTitle;
        document.getElementById("incident-target").textContent = state.currentIncident.targetStation;
        document.getElementById("incident-time").textContent = state.currentIncident.remainingSeconds + "s";
    } else {
        banner.style.display = "none";
    }
}

function updateModules(modules, state) {
    if (!modules) return;

    const activeTarget = (state && state.currentIncident && state.currentIncident.targetStation) ? state.currentIncident.targetStation : "";

    const moduleMap = {
        "MODULE_01_START": { prefix: "m01", name: "M01 START" },
        "MODULE_02_POTEN": { prefix: "m02", name: "M02 RADAR" },
        "MODULE_03_SW": { prefix: "m03", name: "M03 POWER" },
        "MODULE_04_AI": { prefix: "m04", name: "M04 AI" }
    };

    modules.forEach(m => {
        const info = moduleMap[m.id];
        if (!info) return;

        const elOnline = document.getElementById(info.prefix + "-online");
        const elState = document.getElementById(info.prefix + "-state");
        const elTel = document.getElementById(info.prefix + "-telemetry");

        if (elOnline) {
            const link = m.link || (m.online ? "online" : "unknown");
            if (link === "offline") {
                elOnline.textContent = "OFFLINE";
                elOnline.className = "status-badge badge-red";
            } else if (link === "online") {
                elOnline.textContent = "ONLINE";
                elOnline.className = "status-badge badge-green";
            } else {
                elOnline.textContent = "BRAK SYGNAŁU";
                elOnline.className = "status-badge badge-gray";
            }
        }

        if (elState) {
            elState.textContent = m.state || "UNKNOWN";
            if (m.state === "PLAYING") {
                elState.style.color = "#ffb4ab";
            } else if (m.state === "SOLVED") {
                elState.style.color = "#59fa7e";
            } else {
                elState.style.color = "#ffba38";
            }
        }

        if (elTel) {
            let telHtml = "";
            const isBroken = (m.id === activeTarget) || (m.state === "PLAYING");
            const raw = (m.telemetry || "").trim();

            if (isBroken && raw) {
                if (m.id === "MODULE_03_SW" && raw.startsWith("SW:")) {
                    const bits = raw.substring(3).split("").join(" ");
                    telHtml = `Szyny: [ ${bits} ]`;
                } else if (m.id === "MODULE_04_AI") {
                    let puzPart = raw;
                    let streakPart = "";
                    if (raw.includes("|")) {
                        const chunks = raw.split("|");
                        puzPart = chunks[0];
                        streakPart = chunks[1] || "";
                    }

                    if (puzPart.startsWith("PUZ:")) {
                        const p = puzPart.substring(4).split(":");
                        if (p.length >= 2) {
                            lastAiPuzzle.type = p[0];
                            lastAiPuzzle.nums = (p[1] || "").split(",");
                            lastAiPuzzle.correct = parseInt(p[2] || "0");
                        }
                    }

                    if (streakPart.startsWith("STREAK:")) {
                        lastAiStreak = parseInt(streakPart.substring(7) || "0");
                    } else if (raw.startsWith("STREAK:")) {
                        lastAiStreak = parseInt(raw.substring(7) || "0");
                    } else if (raw === "WRONG") {
                        lastAiStreak = 0;
                    }

                    if (lastAiPuzzle.type && lastAiPuzzle.nums.length >= 3) {
                        const numDisplay = lastAiPuzzle.nums.map((n, i) => {
                            if (i + 1 === lastAiPuzzle.correct) {
                                return `<span style="color:#59fa7e; font-weight:bold; background:rgba(89,250,126,0.18); padding:1px 5px; border-radius:3px; border:1px solid rgba(89,250,126,0.4);">${escapeHtml(n)} (W${i+1})</span>`;
                            }
                            return `<span style="color:#e0e2ec;">${escapeHtml(n)}</span>`;
                        }).join(" | ");

                        telHtml = `<div style="font-size: 0.8rem; margin-top: 4px; line-height: 1.45;">
                            <div>Typ: <strong style="color:#00daf3;">${escapeHtml(formatPuzzleType(lastAiPuzzle.type))}</strong></div>
                            <div style="margin: 2px 0;">Liczby: [ ${numDisplay} ]</div>
                            <div>Seria: <strong style="color:#59fa7e;">${lastAiStreak}/6</strong> poprawnych</div>
                        </div>`;
                    } else if (raw.startsWith("STREAK:")) {
                        telHtml = `Seria: ${raw.substring(7)}/6 poprawnych`;
                    } else if (raw === "WRONG") {
                        telHtml = `<span style="color:#ffb4ab;">Anomalia (błąd serii)</span>`;
                    } else {
                        telHtml = escapeHtml(raw);
                    }
                } else if (m.id === "MODULE_02_POTEN" && (raw.includes(":") || raw.startsWith("POS:"))) {
                    telHtml = `Odczyt: ${escapeHtml(raw)}`;
                } else if (raw !== "LOBBY" && raw !== "PLAYING" && raw !== "PONG" && raw !== "ONLINE") {
                    telHtml = escapeHtml(raw);
                }
            }

            elTel.innerHTML = telHtml;
            elTel.style.display = telHtml ? "block" : "none";
        }
    });
}

function updateChat(chatList) {
    const box = document.getElementById("chat-box");
    if (!box) return;

    if (!chatList || chatList.length === 0) {
        box.innerHTML = '<small style="color: #777;">Brak wiadomości w historii.</small>';
        return;
    }

    let html = "";
    chatList.forEach(c => {
        let cls = "chat-from-system";
        if (c.from === "GRACZE") cls = "chat-from-players";
        else if (c.from === "MISTRZ GRY" || c.from === "KAPITAN" || c.from === "CENTRALA" || c.from === "DOWÓDZTWO") cls = "chat-from-gm";

        html += `<div class="chat-msg ${cls}">
            <strong style="font-size: 0.8rem;">[${c.time}] ${escapeHtml(c.from)}:</strong> ${escapeHtml(c.text)}
        </div>`;
    });

    const isAtBottom = box.scrollHeight - box.clientHeight <= box.scrollTop + 50;
    box.innerHTML = html;
    if (isAtBottom) {
        box.scrollTop = box.scrollHeight;
    }
}

function updateLogs(logList) {
    const box = document.getElementById("terminal-logs");
    if (!box) return;

    if (!logList || logList.length === 0) {
        box.textContent = "Brak zarejestrowanych logów.";
        return;
    }

    let text = "";
    logList.forEach(l => {
        text += `[${l.time}] [${l.source || "LOG"}] ${l.text}\n`;
    });

    const isAtBottom = box.scrollHeight - box.clientHeight <= box.scrollTop + 50;
    box.textContent = text;
    if (isAtBottom) {
        box.scrollTop = box.scrollHeight;
    }
}

function allPreflightGreen(list) {
    if (!list || list.length < 4) return false;
    for (let i = 0; i < list.length; i++) {
        if (list[i].grade !== "stabilne" && list[i].grade !== "green") return false;
    }
    return true;
}

function updatePreflight(state) {
    preflightRunning = !!state.isPreflightRunning;
    if (state.preflight && state.preflight.length > 0) {
        lastPreflight = state.preflight;
    }

    const fb = document.getElementById("preflight-feedback");
    const body = document.getElementById("preflight-body");
    const btnPreflight = document.getElementById("btn-preflight");
    const btnArm = document.getElementById("btn-arm-session");

    if (btnPreflight && btnArm) {
        if (preflightRunning) {
            btnPreflight.disabled = true;
            btnPreflight.textContent = "Trwa test radia (PING)...";
            btnPreflight.className = "btn-cta-active";
            btnArm.disabled = true;
            btnArm.className = "btn-cta-idle secondary";
        } else if (lastPreflight.length === 0) {
            btnPreflight.disabled = false;
            btnPreflight.textContent = "Uruchom test radia";
            btnPreflight.className = "btn-cta-active";
            btnArm.disabled = false;
            btnArm.textContent = "Uzbrój sesję i otwórz pulpit";
            btnArm.className = "btn-cta-idle secondary";
        } else {
            btnPreflight.disabled = false;
            btnPreflight.textContent = "Powtórz test radia";
            btnPreflight.className = "secondary btn-cta-idle";
            btnArm.disabled = false;
            btnArm.textContent = "Uzbrój sesję i otwórz pulpit →";
            btnArm.className = "btn-cta-ready";
        }
    }

    if (!fb || !body) return;

    if (preflightRunning) {
        fb.textContent = "Test w toku (PING/PONG, ok. 20–30 s)…";
        fb.style.color = "#ffba38";
    } else if (lastPreflight.length === 0) {
        fb.textContent = "";
    } else {
        fb.textContent = "Test radia zakończony.";
        fb.style.color = "#59fa7e";
    }

    if (lastPreflight.length === 0) {
        body.innerHTML = "<tr><td colspan=\"7\">Brak wyników — odpal test przed rozstawieniem w terenie.</td></tr>";
        return;
    }

    let html = "";
    lastPreflight.forEach(r => {
        const att = r.attempts || {};
        const hist = (att["1"] || 0) + "/" + (att["2"] || 0) + "/" + (att["3"] || 0) + "/" + (att["4"] || 0);
        let gradeLabel = r.grade || "none";
        let gradeColor = "#9e8e78";
        if (r.grade === "stabilne" || r.grade === "green") { gradeLabel = "stabilne"; gradeColor = "#59fa7e"; }
        else if (r.grade === "graniczne" || r.grade === "yellow") { gradeLabel = "graniczne"; gradeColor = "#ffba38"; }
        else if (r.grade === "niestabilne" || r.grade === "red") { gradeLabel = "niestabilne"; gradeColor = "#ffb4ab"; }

        html += `<tr>
            <td>${escapeHtml(r.moduleId)}</td>
            <td>${Number(r.pdrPercent).toFixed(0)}%</td>
            <td>${Number(r.avgRttMs).toFixed(0)} ms</td>
            <td>${Number(r.maxRttMs).toFixed(0)} ms</td>
            <td>${hist}</td>
            <td style="color:${gradeColor}; font-weight:bold;">${gradeLabel}</td>
            <td>${escapeHtml(r.recommendation || "—")}</td>
        </tr>`;
    });
    body.innerHTML = html;
}

async function startPreflight() {
    const fb = document.getElementById("preflight-feedback");
    try {
        const res = await fetch("/api/preflight", { method: "POST" });
        const result = await res.json();
        if (!result.isOK) {
            fb.textContent = "Błąd: " + result.error;
            fb.style.color = "#ffb4ab";
        } else {
            fb.textContent = "Test wystartował…";
            fb.style.color = "#ffba38";
        }
    } catch (err) {
        fb.textContent = "Błąd sieci: " + err.message;
        fb.style.color = "#ffb4ab";
    }
}

async function armSession() {
    const feedback = document.getElementById("preflight-feedback");
    const fileName = chosenFile || document.getElementById("select-scenario").value;

    if (!fileName) {
        feedback.textContent = "Wróć i wybierz plik scenariusza.";
        feedback.style.color = "#ffb4ab";
        return;
    }

    if (!allPreflightGreen(lastPreflight)) {
        const msg = lastPreflight.length < 4
            ? "Nie było pełnego testu radia. Uzbroić sesję mimo to?"
            : "Test radia nie jest w pełni zielony. Uzbroić sesję mimo to?";
        if (!confirm(msg)) {
            return;
        }
    }

    try {
        const res = await fetch("/api/arm", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ fileName: fileName })
        });
        const result = await res.json();
        if (result.isOK) {
            feedback.textContent = "Uzbrojono: " + fileName;
            feedback.style.color = "#59fa7e";
            showStep(3);
        } else {
            feedback.textContent = "Błąd: " + result.error;
            feedback.style.color = "#ffb4ab";
        }
    } catch (err) {
        feedback.textContent = "Błąd sieci: " + err.message;
        feedback.style.color = "#ffb4ab";
    }
}

async function triggerIncident() {
    const feedback = document.getElementById("control-feedback");
    try {
        const res = await fetch("/api/incident/trigger", { method: "POST" });
        const result = await res.json();
        if (!result.isOK) {
            feedback.textContent = "Błąd: " + result.error;
            feedback.style.color = "#ffb4ab";
        } else {
            feedback.textContent = "Wywołano awarię.";
            feedback.style.color = "#59fa7e";
        }
    } catch (err) {
        feedback.textContent = "Błąd sieci: " + err.message;
        feedback.style.color = "#ffb4ab";
    }
}

async function repairIncident() {
    const feedback = document.getElementById("control-feedback");
    try {
        const res = await fetch("/api/incident/repair", { method: "POST" });
        const result = await res.json();
        if (!result.isOK) {
            feedback.textContent = "Błąd: " + result.error;
            feedback.style.color = "#ffb4ab";
        } else {
            feedback.textContent = "Wysłano naprawę (RESET).";
            feedback.style.color = "#59fa7e";
        }
    } catch (err) {
        feedback.textContent = "Błąd sieci: " + err.message;
        feedback.style.color = "#ffb4ab";
    }
}

async function sendChat() {
    const inputSender = document.getElementById("input-sender");
    const inputChat = document.getElementById("input-chat");
    if (!inputChat) return;

    let sender = (inputSender ? inputSender.value : "MISTRZ GRY").trim().toUpperCase() || "MISTRZ GRY";
    if (sender.length > 20) {
        sender = sender.substring(0, 20);
    }
    const text = inputChat.value.trim();
    if (!text) return;

    try {
        const res = await fetch("/api/chat", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ sender: sender, text: text })
        });
        const result = await res.json();
        if (result.isOK) {
            inputChat.value = "";
        } else {
            alert("Błąd wysyłania: " + result.error);
        }
    } catch (err) {
        alert("Błąd sieci: " + err.message);
    }
}

function setComFeedback(text, color) {
    document.querySelectorAll("#com-feedback, #com-feedback-2").forEach(el => {
        el.textContent = text;
        el.style.color = color;
    });
}

function visibleComSelect() {
    const selects = document.querySelectorAll("select.select-com");
    for (let i = 0; i < selects.length; i++) {
        const section = selects[i].closest("section");
        if (section && !section.hidden) {
            return selects[i];
        }
    }
    return selects[0] || null;
}

function updateSerialUi(state) {
    const ports = state.serialPorts || [];
    const listKey = ports.join("|");
    document.querySelectorAll("select.select-com").forEach(select => {
        if (select.dataset.portKey !== listKey) {
            select.dataset.portKey = listKey;
            const keep = select.value;
            select.innerHTML = "";
            if (ports.length === 0) {
                select.innerHTML = '<option value="">Brak portów COM</option>';
            } else {
                ports.forEach(p => {
                    const opt = document.createElement("option");
                    opt.value = p;
                    opt.textContent = p;
                    select.appendChild(opt);
                });
                if (state.usbPort && ports.indexOf(state.usbPort) >= 0) {
                    select.value = state.usbPort;
                } else if (keep && ports.indexOf(keep) >= 0) {
                    select.value = keep;
                }
            }
        } else if (state.usbPort && ports.indexOf(state.usbPort) >= 0) {
            select.value = state.usbPort;
        }
    });

    const detecting = !!state.serialDetecting;
    const locked = state.phase === "Mission" || state.phase === "Paused" || !!state.gameOver;
    document.querySelectorAll(".btn-detect-com").forEach(btn => {
        btn.disabled = detecting || locked;
    });
    document.querySelectorAll(".btn-connect-com").forEach(btn => {
        btn.disabled = detecting || locked;
    });

    if (detecting) {
        setComFeedback("Nasłuchuję odcisku Gateway…", "#ffba38");
    } else if (state.usbConnected) {
        setComFeedback("Gateway: " + (state.usbPort || "połączono"), "#59fa7e");
    } else {
        setComFeedback("USB rozłączone — wykryj albo wybierz COM.", "#ffb4ab");
    }
}

async function detectGateway() {
    setComFeedback("Nasłuchuję odcisku Gateway…", "#ffba38");
    try {
        const res = await fetch("/api/serial/detect", { method: "POST" });
        const result = await res.json();
        if (!result.isOK) {
            setComFeedback("Błąd: " + result.error, "#ffb4ab");
        } else {
            setComFeedback("Wykryto Gateway.", "#59fa7e");
        }
    } catch (err) {
        setComFeedback("Błąd sieci: " + err.message, "#ffb4ab");
    }
}

async function connectSelectedCom() {
    const select = visibleComSelect();
    const port = select ? select.value : "";
    if (!port) {
        setComFeedback("Wybierz port COM.", "#ffb4ab");
        return;
    }
    try {
        const res = await fetch("/api/serial/connect", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ portName: port })
        });
        const result = await res.json();
        if (!result.isOK) {
            setComFeedback("Błąd: " + result.error, "#ffb4ab");
        } else {
            setComFeedback("Połączono z " + port + ".", "#59fa7e");
        }
    } catch (err) {
        setComFeedback("Błąd sieci: " + err.message, "#ffb4ab");
    }
}

function escapeHtml(str) {
    if (!str) return "";
    return str.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
}

function formatPuzzleType(type) {
    if (!type) return "—";
    const u = type.toUpperCase();
    if (u === "PARZYSTOSC" || u.includes("PARZYST")) return "Wskaż liczbę parzystą";
    if (u === "PODZIELNE_5" || u.includes("PODZIEL")) return "Wskaż liczbę podzielną przez 5";
    if (u === "TYSIACE" || u.includes("TYSI") || u.includes("RZ")) return "Wskaż inny rząd tysięcy";
    if (u === "NAJWIEKSZA" || u.includes("NAJWI")) return "Wskaż największą liczbę";
    return type;
}
