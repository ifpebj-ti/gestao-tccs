import { sleep, group } from 'k6';
import { THRESHOLDS } from '../config/thresholds.js';
import { ENV } from '../config/environments.js';
import { authenticate } from '../flows/auth.flow.js';
import { getHomeDashboard } from '../flows/home.flow.js';
import { getTccList, getTccWorkflow, getPendingBankingEvaluations } from '../flows/tcc.flow.js';
import { getActiveSemesters, getPendingSignatures } from '../flows/catalog.flow.js';

export const options = {
    setupTimeout: '5m',
    stages: [
        { duration: '20s', target: 5 },   // Aquecimento (warm-up): 5 VUs
        { duration: '40s', target: 15 },  // Carga moderada sustentada: 15 VUs
        { duration: '30s', target: 30 },  // Pico de concorrência: 30 VUs
        { duration: '15s', target: 0 },   // Ramp-down e encerramento
    ],
    thresholds: THRESHOLDS.load,
};

export function setup() {
    // Use distinct seeded identities so the per-user API rate limit is not shared by every VU.
    const tokens = [];
    const userCount = Number(__ENV.K6_USER_COUNT || 30);

    if (!Number.isInteger(userCount) || userCount < 30 || userCount > 100) {
        throw new Error('Load test requires K6_USER_COUNT between 30 and 100.');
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
        sleep(2);
        return;
    }

    group('Carga - Dashboard e Consultas', () => {
        getHomeDashboard(authHeaders);
        getTccList(authHeaders);
        getActiveSemesters(authHeaders);
    });

    sleep(Math.random() * 1.5 + 0.5); // think time entre 0.5s e 2s

    group('Carga - Workflow, Bancas e Assinaturas', () => {
        getTccWorkflow(authHeaders);
        getPendingBankingEvaluations(authHeaders);
        getPendingSignatures(authHeaders);
    });

    sleep(1);
}
