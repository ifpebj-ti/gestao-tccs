import { sleep, group } from 'k6';
import { THRESHOLDS } from '../config/thresholds.js';
import { ENV } from '../config/environments.js';
import { authenticate } from '../flows/auth.flow.js';
import { getHomeDashboard } from '../flows/home.flow.js';
import { getTccList, getTccWorkflow, getPendingBankingEvaluations } from '../flows/tcc.flow.js';
import { getActiveSemesters, getPendingSignatures } from '../flows/catalog.flow.js';

export const options = {
    setupTimeout: '15m',
    stages: [
        { duration: '20s', target: 20 },  // Rampa inicial rápida: 20 VUs
        { duration: '40s', target: 60 },  // Carga pesada sustentada: 60 VUs
        { duration: '40s', target: 100 }, // Pico extremo de estresse: 100 VUs
        { duration: '20s', target: 0 },   // Desaceleração / Ramp-down
    ],
    thresholds: THRESHOLDS.stress,
};

export function setup() {
    // Use distinct seeded identities so the per-user API rate limit is not shared by every VU.
    const tokens = [];
    const userCount = Number(__ENV.K6_USER_COUNT || 100);

    if (userCount !== 100) {
        throw new Error('Stress test requires K6_USER_COUNT=100.');
    }

    for (let index = 1; index <= userCount; index++) {
        const email = `dev-k6-${String(index).padStart(2, '0')}@ifpe.edu.br`;
        const token = authenticate(email, ENV.AUTH.PASSWORD);
        if (!token) {
            throw new Error(`Não foi possível autenticar a conta de teste ${email}.`);
        }
        tokens.push(token);
        // The API permits 10 login attempts per source IP per minute.
        if (index < userCount) sleep(7);
    }

    return tokens;
}

export default function (tokens) {
    const authHeaders = tokens[__VU - 1];
    if (!authHeaders) {
        sleep(1);
        return;
    }

    group('Estresse - Consultas Principais', () => {
        getHomeDashboard(authHeaders);
        getTccList(authHeaders);
        getActiveSemesters(authHeaders);
    });

    // Six requests per iteration; leave enough think time to stay below the
    // API's 240 authenticated requests/minute limit for each synthetic user.
    sleep(1.1 + Math.random() * 0.4);

    group('Estresse - Workflow, Bancas e Assinaturas', () => {
        getTccWorkflow(authHeaders);
        getPendingBankingEvaluations(authHeaders);
        getPendingSignatures(authHeaders);
    });

    sleep(1.1 + Math.random() * 0.4);
}
