for (const picker of document.querySelectorAll("[data-photo-picker]")) {
    const input = picker.querySelector("input");
    const preview = picker.querySelector("img");
    let imageUrl;
    input.addEventListener("change", () => {
        if (imageUrl) URL.revokeObjectURL(imageUrl);
        const image = input.files[0];
        imageUrl = image ? URL.createObjectURL(image) : undefined;
        preview.hidden = true;
        if (imageUrl) preview.src = imageUrl;
        else preview.removeAttribute("src");
    });
    preview.addEventListener("load", () => { preview.hidden = false; });
}
