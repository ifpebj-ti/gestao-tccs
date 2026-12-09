import http from 'k6/http';
import { check } from 'k6';
import { getFullUrl } from '../config/environments.js';

/**
 * Consulta os semestres letivos ativos.
 * @param {object} authHeaders Headers com Bearer Token
 */
export function getActiveSemesters(authHeaders) {
    if (!authHeaders) return false;

    const url = getFullUrl('/api/Semester/active');
    const params = {
        headers: authHeaders,
        tags: { name: 'GET /api/Semester/active' },
    };

    const res = http.get(url, params);

    return check(res, {
        'semesters_active: status 200': (r) => r.status === 200,
        'semesters_active: retorno em lista': (r) => {
            try {
                return Array.isArray(r.json());
            } catch {
                return false;
            }
        },
    });
}

/**
 * Consulta todas as assinaturas pendentes do usuário logado.
 * @param {object} authHeaders Headers com Bearer Token
 */
export function getPendingSignatures(authHeaders) {
    if (!authHeaders) return false;

    const url = getFullUrl('/api/Signature/pending');
    const params = {
        headers: authHeaders,
        tags: { name: 'GET /api/Signature/pending' },
    };

    const res = http.get(url, params);

    return check(res, {
        'signature_pending: status 200': (r) => r.status === 200,
    });
}
