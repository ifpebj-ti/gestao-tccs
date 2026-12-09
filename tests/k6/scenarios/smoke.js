import { sleep, group } from 'k6';
import { THRESHOLDS } from '../config/thresholds.js';
import { authenticate } from '../flows/auth.flow.js';
import { getHomeDashboard } from '../flows/home.flow.js';
import { getTccList, getTccWorkflow, getPendingBankingEvaluations } from '../flows/tcc.flow.js';
import { getActiveSemesters, getPendingSignatures } from '../flows/catalog.flow.js';

export const options = {
    vus: 3,
    duration: '30s',
    thresholds: THRESHOLDS.smoke,
};

export function setup() {
    // Aquecimento inicial da API para compilação JIT e abertura de pool de conexão
    return authenticate();
}

export default function (authHeaders) {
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
