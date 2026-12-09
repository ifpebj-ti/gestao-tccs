/**
 * Configurações de ambiente para execução dos testes k6.
 * Valores podem ser sobrescritos por variáveis de ambiente CLI via `-e VAR=valor`.
 */

export const ENV = {
    BASE_URL: (__ENV.BASE_URL || 'http://localhost:5284').replace(/\/+$/, ''),
    AUTH: {
        EMAIL: __ENV.AUTH_EMAIL || 'dev-test@ifpe.edu.br',
        PASSWORD: __ENV.AUTH_PASSWORD || 'Senha@123',
    },
    TIMEOUTS: {
        DEFAULT: '15s',
    },
};

export function getFullUrl(path) {
    const cleanPath = path.startsWith('/') ? path : `/${path}`;
    return `${ENV.BASE_URL}${cleanPath}`;
}
