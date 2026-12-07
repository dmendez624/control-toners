window.ct = {
    /** Descarga un archivo generado en el servidor (DotNetStreamReference). */
    descargar: async function (nombre, streamRef) {
        const buffer = await streamRef.arrayBuffer();
        const tipo = nombre.toLowerCase().endsWith('.pdf')
            ? 'application/pdf'
            : 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet';
        const blob = new Blob([buffer], { type: tipo });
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
        const html = document.documentElement;
        // Cruce suave de colores (ver html.cambiando-tema en app.css); se omite si el usuario pidió menos movimiento.
        if (!window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
            html.classList.add('cambiando-tema');
            clearTimeout(window.ct._temaTimer);
            window.ct._temaTimer = setTimeout(() => html.classList.remove('cambiando-tema'), 320);
        }
        html.classList.remove('pre-oscuro', 'pre-claro');
        html.classList.add(oscuro ? 'pre-oscuro' : 'pre-claro');
    },

    enfocar: function (selector) {
        const el = document.querySelector(selector);
        if (el) el.focus();
    }
};
