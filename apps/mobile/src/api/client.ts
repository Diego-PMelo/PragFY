import createClient from 'openapi-fetch';

import type { components, paths } from './schema';

/**
 * Endereço da API. No navegador, o padrão (localhost) funciona.
 * No celular, com o Expo Go, use o IP do computador na rede, por exemplo:
 *   EXPO_PUBLIC_API_URL=http://192.168.0.10:5080 npx expo start
 */
export const API_URL = process.env.EXPO_PUBLIC_API_URL ?? 'http://localhost:5080';

/** Cliente tipado: os tipos vêm do OpenAPI da API (npm run gerar:api). */
export const api = createClient<paths>({ baseUrl: API_URL });

export type Catalogo = components['schemas']['CatalogoResposta'];
export type Categoria = components['schemas']['CategoriaResposta'];
export type Grupo = components['schemas']['GrupoResposta'];
