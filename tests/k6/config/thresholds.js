/**
 * Definição centralizada de limiares (Thresholds) de aceite de performance (SLOs).
 */

export const THRESHOLDS = {
    // Para testes de fumaça (validação de integridade funcional sob carga leve)
    smoke: {
        http_req_failed: ['rate<0.01'], // menos de 1% de erros
        http_req_duration: ['p(95)<1000'], // 95% das requisições abaixo de 1 segundo
        checks: ['rate>0.99'], // mais de 99% das verificações funcionais aprovadas
    },

    // Para testes de carga progressiva (concorrência normal/esperada)
    load: {
        http_req_failed: ['rate<0.02'], // menos de 2% de erros
        http_req_duration: [
            'p(90)<500',   // 90% abaixo de 500ms
            'p(95)<1000',  // 95% abaixo de 1s
            'p(99)<2000',  // 99% abaixo de 2s
        ],
        checks: ['rate>0.99'], // mais de 99% das verificações funcionais aprovadas
    },

    // Para testes de estresse (encontrar ponto de quebra)
    stress: {
        http_req_failed: ['rate<0.05'], // tolerância de até 5% de falhas no ápice
        http_req_duration: ['p(95)<3000'],
        checks: ['rate>0.99'], // o cenário diagnóstico também evidencia perda funcional
    },
};
