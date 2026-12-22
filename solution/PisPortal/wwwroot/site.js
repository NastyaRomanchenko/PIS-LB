for (const button of document.querySelectorAll("[data-phone]")) {
    button.addEventListener("click", () => {
        document.querySelector('[name="phone"]').value = button.dataset.phone;
        document.querySelector('[name="code"]').value = "123456";
        document.querySelector(".login .primary").focus();
    });
}

const purpose = document.querySelector('[name="EntryPurpose"]');
if (purpose) {
    const field = document.getElementById("work-date");
    function toggleWorkDate() {
        field.hidden = purpose.value !== "Work";
        field.querySelector("input").disabled = field.hidden;
    }
    purpose.addEventListener("change", toggleWorkDate);
    toggleWorkDate();
}

const city = document.querySelector('[name="PlaceOfStay"]');
if (city) {
    const insurer = document.querySelector('select[name="OrgId"]');
    function filterOffices() {
        for (const option of insurer.querySelectorAll("[data-city]")) {
            option.disabled = option.hidden = option.dataset.city !== city.value;
            if (option.selected && option.disabled) insurer.value = "";
        }
    }
    city.addEventListener("change", filterOffices);
    filterOffices();
}

for (const form of document.querySelectorAll("form[data-application]")) {
    form.addEventListener("submit", async event => {
        event.preventDefault();
        const message = form.querySelector(".error");
        const submit = form.querySelector("button");
        if (submit.disabled) return;
        submit.disabled = true;
        message.hidden = true;
        try {
            const response = await fetch(form.action, { method: "POST", body: new FormData(form) });
            if (response.redirected) {
                location.assign(response.url);
                return;
            }
            if (response.status === 413) throw new Error("Общий размер файлов слишком большой.");
            const data = await response.json().catch(() => null);
            if (!response.ok || !data?.appId) {
                const errors = data?.errors;
                if (errors?.length > 1) throw new Error(errors.map(text => "• " + text).join("\n"));
                throw new Error(data?.error || "Обновите страницу и попробуйте ещё раз.");
            }
            location.assign("/applications/" + data.appId);
        } catch (error) {
            message.textContent = error.message;
            message.hidden = false;
            message.scrollIntoView({ block: "nearest" });
            submit.disabled = false;
        }
    });
}

document.getElementById("print")?.addEventListener("click", () => window.print());
