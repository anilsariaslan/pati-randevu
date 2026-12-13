const bookingForm = document.querySelector("#booking-form");

if (bookingForm) {
    const { PetId, ClinicalServiceId, Date: date, VeterinarianId, Time: time } = bookingForm.elements;
    const message = document.querySelector("#slot-message");
    const results = document.querySelector("#slot-results");
    let request;

    function highlightSlot() {
        for (const option of results.children) {
            const selected = option.dataset.veterinarianId === VeterinarianId.value
                && option.dataset.time === time.value;
            option.classList.toggle("active", selected);
            option.setAttribute("aria-pressed", String(selected));
        }
    }

    async function loadSlots(clearSelection) {
        request?.abort();
        results.replaceChildren();
        if (clearSelection) {
            VeterinarianId.value = "";
            time.value = "";
        }
        if (!ClinicalServiceId.value || !date.value) {
            message.textContent = "Hizmet ve tarih seçin.";
            return;
        }

        request = new AbortController();
        const signal = request.signal;
        const params = new URLSearchParams({ serviceId: ClinicalServiceId.value, date: date.value });
        if (PetId.value) params.set("petId", PetId.value);
        if (bookingForm.dataset.appointmentId) params.set("appointmentId", bookingForm.dataset.appointmentId);
        message.textContent = "Uygun saatler yükleniyor…";

        try {
            const response = await fetch(bookingForm.dataset.availabilityUrl + "?" + params, { signal });
            if (signal.aborted) return;
            if (response.status === 401) {
                message.textContent = "Uygun saatleri görmek için yeniden giriş yapın.";
                return;
            }
            if (!response.ok) throw new Error("Uygun saatler alınamadı.");
            const slots = await response.json();
            if (signal.aborted) return;
            message.textContent = slots.length ? "Hekimi ve başlangıç saatini seçin."
                : "Bu tarihte uygun saat bulunmuyor.";
            for (const slot of slots) {
                const button = document.createElement("button");
                button.type = "button";
                button.className = "btn btn-sm btn-outline-primary";
                button.dataset.veterinarianId = String(slot.veterinarianId);
                button.dataset.time = slot.time.slice(0, 5);
                button.textContent = button.dataset.time + " · " + slot.veterinarian;
                button.addEventListener("click", () => {
                    VeterinarianId.value = button.dataset.veterinarianId;
                    time.value = button.dataset.time;
                    highlightSlot();
                });
                results.append(button);
            }
            highlightSlot();
        } catch {
            if (!signal.aborted) message.textContent = "Uygun saatler getirilemedi. Tarih ve hizmeti kontrol edin.";
        }
    }

    for (const field of [PetId, ClinicalServiceId, date]) {
        field.addEventListener("change", () => loadSlots(true));
    }
    VeterinarianId.addEventListener("change", highlightSlot);
    time.addEventListener("input", highlightSlot);
    loadSlots(false);
}
