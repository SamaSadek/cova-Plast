const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)");

const siteHeader = document.querySelector("[data-site-header]");
if (siteHeader) {
    const menuToggle = siteHeader.querySelector("[data-site-menu-toggle]");
    const navigation = document.getElementById(menuToggle.getAttribute("aria-controls"));
    const mobileNavigation = window.matchMedia("(max-width: 720px)");

    function setMenu(open) {
        menuToggle.setAttribute("aria-expanded", String(open));
        siteHeader.toggleAttribute("data-menu-open", open);
    }

    menuToggle.addEventListener("click", () => {
        const open = menuToggle.getAttribute("aria-expanded") === "false";
        setMenu(open);
        if (open) navigation.querySelector("a").focus();
    });
    siteHeader.addEventListener("keydown", event => {
        if (event.key !== "Escape" || !siteHeader.hasAttribute("data-menu-open")) return;
        setMenu(false);
        menuToggle.focus();
    });
    siteHeader.addEventListener("focusout", event => {
        if (event.relatedTarget && !siteHeader.contains(event.relatedTarget)) setMenu(false);
    });
    document.addEventListener("click", event => {
        if (!siteHeader.contains(event.target)) setMenu(false);
    });
    mobileNavigation.addEventListener("change", () => setMenu(false));
    siteHeader.setAttribute("data-menu-ready", "");
}

const heroPreview = document.querySelector("[data-hero-preview]");
if (heroPreview) {
    const controls = heroPreview.querySelector(".hero-preview-controls");
    const image = heroPreview.querySelector("img");
    const palettes = [...controls.querySelectorAll(".hero-swatches")];
    const selections = palettes.map(palette => palette.querySelector("button"));
    const next = controls.querySelector(".hero-preview-next");
    const action = next.querySelector("[data-preview-action]");
    const status = controls.querySelector("[role='status']");
    let active = 0;
    let revision = 0;
    let animation;

    async function show(button, index) {
        const request = ++revision;
        if (image.getAttribute("src") !== button.dataset.previewSrc) {
            const candidate = new Image();
            candidate.src = button.dataset.previewSrc;
            try {
                await candidate.decode();
            } catch {
                return;
            }
            if (request !== revision) return;
            image.src = candidate.src;
            animation?.cancel();
            if (!reducedMotion.matches) {
                animation = image.animate([{ opacity: .55 }, { opacity: 1 }], { duration: 220 });
            }
        }
        image.alt = button.dataset.previewLabel;
        status.textContent = image.alt;
        selections[index].setAttribute("aria-pressed", "false");
        selections[index] = button;
        button.setAttribute("aria-pressed", "true");
        active = index;
        palettes.forEach((palette, position) => { palette.hidden = position !== active; });
        action.textContent = active === 0 ? next.dataset.showTable : next.dataset.showChair;
    }

    palettes.forEach((palette, index) => {
        palette.hidden = index !== active;
        palette.addEventListener("click", event => {
            const button = event.target.closest("[data-preview-src]");
            if (button) void show(button, index);
        });
    });
    next.addEventListener("click", () => {
        const index = 1 - active;
        void show(selections[index], index);
    });
    controls.hidden = false;
}
const story = document.querySelector(".lyne-story");

if (story) {
    const stage = story.querySelector(".story-stage");
    const pair = story.querySelector(".story-chair-pair");
    const teal = story.querySelector(".story-teal");
    const red = story.querySelector(".story-red");
    const compact = window.matchMedia("(max-width: 720px)");
    const clamp = value => Math.min(1, Math.max(0, value));
    let scheduled = false;
    let previousProgress = -1;

    function paintStory() {
        scheduled = false;
        if (reducedMotion.matches) return;
        const distance = story.offsetHeight - stage.offsetHeight;
        const progress = clamp(-story.getBoundingClientRect().top / Math.max(1, distance));
        if (progress === previousProgress) return;
        previousProgress = progress;
        const mix = clamp((progress - 0.16) / 0.68);
        const swap = mix * mix * (3 - 2 * mix);
        const direction = document.documentElement.dir === "rtl" ? -1 : 1;
        const x = direction * (compact.matches ? -3 * progress : -12 * progress);
        const rotation = direction * (compact.matches ? -2 * progress : -5 * progress);
        pair.style.transform = `translateX(${x}%) rotate(${rotation}deg)`;
        teal.style.opacity = String(1 - swap);
        red.style.opacity = String(swap);
    }

    function scheduleStory() {
        if (scheduled || reducedMotion.matches) return;
        scheduled = true;
        requestAnimationFrame(paintStory);
    }

    function setMotion() {
        story.classList.toggle("has-motion", !reducedMotion.matches);
        if (reducedMotion.matches) {
            for (const element of [pair, teal, red]) element.removeAttribute("style");
        } else {
            refreshStory();
        }
    }

    function refreshStory() {
        previousProgress = -1;
        scheduleStory();
    }

    addEventListener("scroll", scheduleStory, { passive: true });
    addEventListener("resize", refreshStory);
    reducedMotion.addEventListener("change", setMotion);
    setMotion();
}

const gallery = document.querySelector("[data-gallery]");
if (gallery) {
    const photos = [...gallery.querySelectorAll(".angle-photo img")];
    const controls = gallery.querySelector(".gallery-controls");
    const caption = controls.querySelector("[data-caption]");
    const counter = controls.querySelector("[data-count]");
    const rtl = document.documentElement.dir === "rtl";
    let visible = 0;
    let target = 0;
    let request = 0;

    controls.hidden = false;

    async function advance(step) {
        target = (target + step + photos.length) % photos.length;
        const index = target;
        const revision = ++request;
        const next = photos[index];
        next.loading = "eager";
        try {
            await next.decode();
        } catch {
            if (revision === request) target = visible;
            return;
        }
        if (revision !== request || index === visible) return;
        photos[visible].hidden = true;
        next.hidden = false;
        visible = index;
        caption.textContent = next.alt;
        counter.textContent = `${index + 1} / ${photos.length}`;

        if (!reducedMotion.matches) {
            const drift = 12 * step * (rtl ? -1 : 1);
            next.animate([
                { opacity: 0.25, transform: `translateX(${drift}px) scale(1.02)` },
                { opacity: 1, transform: "none" }
            ], { duration: 420, easing: "cubic-bezier(.2,.7,.2,1)" });
        }
    }

    controls.addEventListener("click", event => {
        const button = event.target.closest("[data-step]");
        if (button) void advance(Number(button.dataset.step));
    });

    controls.addEventListener("keydown", event => {
        if (event.altKey || event.ctrlKey || event.metaKey) return;
        if (event.key !== "ArrowLeft" && event.key !== "ArrowRight") return;
        event.preventDefault();
        void advance((event.key === "ArrowRight" ? 1 : -1) * (rtl ? -1 : 1));
    });
}
