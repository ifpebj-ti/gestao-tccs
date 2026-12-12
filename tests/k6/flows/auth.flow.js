import http from 'k6/http';
import { check } from 'k6';
import { getFullUrl, ENV } from '../config/environments.js';

/**
 * Executa login na API e retorna os headers com token Bearer.
 * @param {string} [email]
 * @param {string} [password]
 * @returns {object|null} Headers contendo Authorization ou null em caso de falha.
 */
export function authenticate(email = ENV.AUTH.EMAIL, password = ENV.AUTH.PASSWORD) {
    if (!email || !password) {
        throw new Error('Configure AUTH_EMAIL and AUTH_PASSWORD using local test credentials.');
    }

    const url = getFullUrl('/api/auth/login');
    const payload = JSON.stringify({
        email: email,
        password: password,
    });

    const params = {
        headers: {
            'Content-Type': 'application/json',
            'Accept': 'application/json',
        },
        tags: { name: 'POST /api/auth/login' },
    };

    const res = http.post(url, payload, params);

    const isOk = check(res, {
        'login: status 200': (r) => r.status === 200,
        'login: accessToken presente': (r) => {
            try {
                const body = r.json();
                return body && typeof body.accessToken === 'string' && body.accessToken.length > 0;
            } catch {
                return false;
            }
        },
    });

    if (!isOk) {
        const iter = typeof __ITER !== 'undefined' ? __ITER : 0;
        const vu = typeof __VU !== 'undefined' ? __VU : 1;
        if (iter === 0 && vu === 1) {
            console.error(`Falha no login [Status ${res.status}]: ${res.body}`);
        }
        return null;
    }

    const token = res.json().accessToken;

    return {
        'Authorization': `Bearer ${token}`,
        'Content-Type': 'application/json',
        'Accept': 'application/json',
    };
}
