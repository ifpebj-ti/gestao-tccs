import http from 'k6/http';
import { check } from 'k6';
import { getFullUrl } from '../config/environments.js';

/**
 * Consulta as informações do dashboard da tela inicial (Home).
 * @param {object} authHeaders Headers com Bearer Token
 */
export function getHomeDashboard(authHeaders) {
    if (!authHeaders) return false;

    const url = getFullUrl('/api/home');
    const params = {
        headers: authHeaders,
        tags: { name: 'GET /api/home' },
    };

    const res = http.get(url, params);

    return check(res, {
        'home: status 200': (r) => r.status === 200,
        'home: resposta JSON válida': (r) => {
            try {
                return r.json() !== null;
            } catch {
                return false;
            }
        },
    });
}
