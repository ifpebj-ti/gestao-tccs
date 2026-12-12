import http from 'k6/http';
import { check } from 'k6';
import { getFullUrl } from '../config/environments.js';

const workflowExpectedStatuses = http.expectedStatuses(200, 204, 404);

/**
 * Consulta listagem de TCCs com filtros.
 * @param {object} authHeaders Headers com Bearer Token
 * @param {object} [queryParams] Parâmetros de filtro
 */
export function getTccList(authHeaders, queryParams = {}) {
    if (!authHeaders) return false;

    let queryString = '';
    const entries = Object.entries(queryParams);
    if (entries.length > 0) {
        queryString = '?' + entries.map(([k, v]) => `${encodeURIComponent(k)}=${encodeURIComponent(v)}`).join('&');
    }

    const url = getFullUrl(`/api/tcc/filter${queryString}`);
    const params = {
        headers: authHeaders,
        tags: { name: 'GET /api/tcc/filter' },
    };

    const res = http.get(url, params);

    return check(res, {
        'tcc_list: status 200': (r) => r.status === 200,
        'tcc_list: retorno em lista': (r) => {
            try {
                const body = r.json();
                return Array.isArray(body);
            } catch {
                return false;
            }
        },
    });
}

/**
 * Consulta workflow de TCC (bancas, etapas e assinaturas).
 * @param {object} authHeaders Headers com Bearer Token
 * @param {number|null} [tccId] Identificador opcional do TCC
 */
export function getTccWorkflow(authHeaders, tccId = null) {
    if (!authHeaders) return false;

    const queryString = tccId ? `?tccId=${tccId}` : '';
    const url = getFullUrl(`/api/tcc/workflow${queryString}`);
    const params = {
        headers: authHeaders,
        // 404 is a valid domain response when the seeded test user has no active TCC.
        responseCallback: workflowExpectedStatuses,
        tags: { name: 'GET /api/tcc/workflow' },
    };

    const res = http.get(url, params);

    return check(res, {
        'tcc_workflow: status esperado (200, 204 ou 404 caso não haja TCC ativo)': (r) =>
            r.status === 200 || r.status === 204 || r.status === 404,
    });
}

/**
 * Consulta avaliações internas pendentes de bancas.
 * @param {object} authHeaders Headers com Bearer Token
 */
export function getPendingBankingEvaluations(authHeaders) {
    if (!authHeaders) return false;

    const url = getFullUrl('/api/tcc/banking/pending-evaluations');
    const params = {
        headers: authHeaders,
        tags: { name: 'GET /api/tcc/banking/pending-evaluations' },
    };

    const res = http.get(url, params);

    return check(res, {
        'banking_pending: status 200': (r) => r.status === 200,
    });
}
