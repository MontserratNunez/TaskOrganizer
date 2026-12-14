// Cambia la cadena de consulta sin navegar, conservando el estado que guarda Blazor en el historial.
export function replaceQuery(page, query) {
    const path = new URL(page, document.baseURI).pathname;

    // Si el usuario ya cambió de sección, no se toca su URL.
    if (location.pathname.replace(/\/$/, '') === path) {
        history.replaceState(history.state, '', path + query);
    }
}
