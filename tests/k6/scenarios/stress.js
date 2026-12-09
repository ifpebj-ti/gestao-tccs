import { sleep, group } from 'k6';
import { THRESHOLDS } from '../config/thresholds.js';
import { ENV } from '../config/environments.js';
import { authenticate } from '../flows/auth.flow.js';
import { getHomeDashboard } from '../flows/home.flow.js';
import { getTccList, getTccWorkflow, getPendingBankingEvaluations } from '../flows/tcc.flow.js';
import { getActiveSemesters, getPendingSignatures } from '../flows/catalog.flow.js';

export const options = {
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
    const userCount = Number(__ENV.K6_USER_COUNT || 10);

    for (let index = 1; index <= userCount; index++) {
        const email = `dev-k6-${String(index).padStart(2, '0')}@ifpe.edu.br`;
        const token = authenticate(email, ENV.AUTH.PASSWORD);
        if (!token) {
            throw new Error(`Não foi possível autenticar a conta de teste ${email}.`);
        }
        tokens.push(token);
    }

    return tokens;
}

export default function (tokens) {
    const authHeaders = tokens[(__VU - 1) % tokens.length];
    if (!authHeaders) {
        sleep(1);
        return;
    }

    group('Estresse - Consultas Principais', () => {
        getHomeDashboard(authHeaders);
        getTccList(authHeaders);
        getActiveSemesters(authHeaders);
    });

    sleep(0.3 + Math.random() * 0.4); // Think time curto para gerar alto volume de requisições

    group('Estresse - Workflow, Bancas e Assinaturas', () => {
        getTccWorkflow(authHeaders);
        getPendingBankingEvaluations(authHeaders);
        getPendingSignatures(authHeaders);
    });

    sleep(0.2 + Math.random() * 0.3);
}
