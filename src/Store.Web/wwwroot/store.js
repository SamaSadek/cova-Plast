const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
const story = document.querySelector(".lyne-story");

if (story) {
    const stage = story.querySelector(".story-stage");
    const teal = story.querySelector(".story-teal");
    const red = story.querySelector(".story-red");
    const close = story.querySelector(".story-close");
    const compact = window.matchMedia("(max-width: 720px)");
    const clamp = value => Math.min(1, Math.max(0, value));
    const ease = value => value * value * (3 - 2 * value);
    let scheduled = false;

    function paintStory() {
        scheduled = false;
        if (reducedMotion.matches) return;
        const bounds = story.getBoundingClientRect();
        const progress = clamp(-bounds.top / Math.max(1, bounds.height - stage.clientHeight));
        const move = ease(clamp(progress / 0.85));
        const swap = ease(clamp((progress - 0.27) / 0.45));
        const reveal = ease(clamp((progress - 0.52) / 0.38));
        const direction = document.documentElement.dir === "rtl" ? -1 : 1;
        const x = compact.matches ? 3 - 6 * move : direction * (25 - 54 * move);
        const y = compact.matches ? 2 + 9 * move : 7 + 4 * move;
        const rotation = direction * (12 - 25 * move);
        const scale = 0.9 + 0.27 * move;
        teal.style.transform = `translate(${x}%, ${y}%) rotate(${rotation}deg) scale(${scale})`;
        red.style.transform = `translate(${x}%, ${y}%) rotate(${rotation + 19 * (1 - swap)}deg) scale(${scale})`;
        teal.style.opacity = String(1 - swap);
        red.style.opacity = String(swap);
        close.style.setProperty("--reveal", String(reveal));
        close.style.transform = `translateY(${(1 - reveal) * 24}px)`;
    }

    function scheduleStory() {
        if (scheduled || reducedMotion.matches) return;
        scheduled = true;
        requestAnimationFrame(paintStory);
    }

    function setMotion() {
        story.classList.toggle("has-motion", !reducedMotion.matches);
        if (reducedMotion.matches) {
            for (const element of [teal, red, close]) element.removeAttribute("style");
        } else {
            scheduleStory();
        }
    }

    addEventListener("scroll", scheduleStory, { passive: true });
    addEventListener("resize", scheduleStory);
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
