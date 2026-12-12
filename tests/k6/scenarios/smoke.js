import { sleep, group } from 'k6';
import { THRESHOLDS } from '../config/thresholds.js';
import { authenticate } from '../flows/auth.flow.js';
import { getHomeDashboard } from '../flows/home.flow.js';
import { getTccList, getTccWorkflow, getPendingBankingEvaluations } from '../flows/tcc.flow.js';
import { getActiveSemesters, getPendingSignatures } from '../flows/catalog.flow.js';

const SMOKE_VUS = 3;

export const options = {
    vus: SMOKE_VUS,
    duration: '30s',
    thresholds: THRESHOLDS.smoke,
};

export function setup() {
    // Give each VU a distinct seeded identity so shared smoke traffic cannot
    // exceed the API's per-user request limit.
    return Array.from({ length: SMOKE_VUS }, (_, index) => {
        const email = `dev-k6-${String(index + 1).padStart(2, '0')}@ifpe.edu.br`;
        const token = authenticate(email);
        if (!token) {
            throw new Error(`Não foi possível autenticar a conta sintética K6 ${index + 1}.`);
        }
        return token;
    });
}

export default function (tokens) {
    const authHeaders = tokens[__VU - 1];
    if (!authHeaders) {
        sleep(2);
        return;
    }

    group('02 - Dashboard Principal e Semestres', () => {
        getHomeDashboard(authHeaders);
        getActiveSemesters(authHeaders);
    });

    sleep(0.5);

    group('03 - Listagem de TCCs', () => {
        getTccList(authHeaders);
    });

    sleep(0.5);

    group('04 - Workflow, Bancas e Assinaturas', () => {
        getTccWorkflow(authHeaders);
        getPendingBankingEvaluations(authHeaders);
        getPendingSignatures(authHeaders);
    });

    sleep(1);
}
