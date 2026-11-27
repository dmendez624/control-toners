window.ct = {
    /** Descarga un archivo generado en el servidor (DotNetStreamReference). */
    descargar: async function (nombre, streamRef) {
        const buffer = await streamRef.arrayBuffer();
        const blob = new Blob([buffer], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' });
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = nombre;
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    },

    /** Devuelve true si el tema guardado (o el del sistema) es oscuro. */
    temaOscuro: function () {
        const t = localStorage.getItem('ct-tema');
        return t ? t === 'oscuro' : window.matchMedia('(prefers-color-scheme: dark)').matches;
    },

    guardarTema: function (oscuro) {
        localStorage.setItem('ct-tema', oscuro ? 'oscuro' : 'claro');
        document.documentElement.classList.remove('pre-oscuro', 'pre-claro');
        document.documentElement.classList.add(oscuro ? 'pre-oscuro' : 'pre-claro');
    },

    enfocar: function (selector) {
        const el = document.querySelector(selector);
        if (el) el.focus();
    }
};
