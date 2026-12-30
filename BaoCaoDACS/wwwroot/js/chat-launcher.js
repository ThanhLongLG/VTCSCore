(() => {
    "use strict";

    const launcher = document.getElementById("chatLauncher");
    if (!launcher) return;

    const SCRIPT_URL = "https://www.gstatic.com/dialogflow-console/fast/messenger/bootstrap.js?v=1";
    const AGENT_ID = "794bf910-6903-46cc-87a0-f7bf47471235";
    let initialized = false;

    launcher.addEventListener("click", () => {
        if (initialized) return;
        initialized = true;
        launcher.hidden = true;

        if (!document.querySelector(`script[src="${SCRIPT_URL}"]`)) {
            const script = document.createElement("script");
            script.src = SCRIPT_URL;
            script.async = true;
            document.body.appendChild(script);
        }

        let messenger = document.querySelector("df-messenger");
        if (!messenger) {
            messenger = document.createElement("df-messenger");
            messenger.setAttribute("intent", "WELCOME");
            messenger.setAttribute("chat-title", "Trợ lý VCT Score");
            messenger.setAttribute("agent-id", AGENT_ID);
            messenger.setAttribute("language-code", "vi");
            messenger.setAttribute("expand", "true");
            messenger.addEventListener("df-messenger-loaded", () => {
                messenger.setAttribute("expand", "true");
            }, { once: true });
            document.body.appendChild(messenger);
        } else {
            messenger.setAttribute("expand", "true");
        }
    });
})();
