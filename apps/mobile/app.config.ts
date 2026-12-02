import type { ConfigContext, ExpoConfig } from 'expo/config';

/**
 * Configuração do app (substitui o app.json).
 *
 * Variantes (ADR 0008), escolhidas por APP_VARIANT: cada uma tem nome e identificador próprios,
 * para as duas edições poderem conviver no mesmo celular. A Pessoal é a padrão.
 *
 * Push no Android (ADR 0009):
 * - PROJETO_EAS: o "projectId" que o `eas init` mostra. Não é segredo. Sem ele, o app roda sem push.
 * - GOOGLE_SERVICES_JSON: caminho do google-services.json do Firebase. No EAS, vem de uma variável do tipo arquivo;
 *   na máquina, o padrão é ./google-services.json (fora do Git).
 */
const PROJETO_EAS: string | undefined = '8aac628f-f076-4619-93e7-541a17f47702';

const VARIANTES = {
  pessoal: { nome: 'PragFy', pacote: 'br.com.pragfy.pessoal' },
  comercial: { nome: 'PragFy', pacote: 'br.com.pragfy' },
} as const;

const variante = VARIANTES[(process.env.APP_VARIANT as keyof typeof VARIANTES) ?? 'pessoal'] ?? VARIANTES.pessoal;
const projetoEas = process.env.EAS_PROJECT_ID ?? PROJETO_EAS;

export default ({ config }: ConfigContext): ExpoConfig => ({
  ...config,
  name: variante.nome,
  slug: 'pragfy',
  version: '0.1.0',
  orientation: 'portrait',
  icon: './assets/images/icon.png',
  scheme: 'pragfy',
  userInterfaceStyle: 'automatic',
  android: {
    package: variante.pacote,
    googleServicesFile: process.env.GOOGLE_SERVICES_JSON ?? './google-services.json',
    adaptiveIcon: {
      backgroundColor: '#120e48',
      foregroundImage: './assets/images/android-icon-foreground.png',
      backgroundImage: './assets/images/android-icon-background.png',
      monochromeImage: './assets/images/android-icon-monochrome.png',
    },
    predictiveBackGestureEnabled: false,
  },
  web: {
    output: 'single',
    favicon: './assets/images/favicon.png',
  },
  plugins: [
    'expo-router',
    [
      'expo-splash-screen',
      {
        backgroundColor: '#120e48',
        image: './assets/images/splash-icon.png',
        imageWidth: 76,
      },
    ],
    'expo-secure-store',
    // O canal "default" é o mesmo que a API usa ao mandar o push (ExpoPush.Canal)
    ['expo-notifications', { color: '#3355ff', defaultChannel: 'default' }],
  ],
  experiments: {
    typedRoutes: true,
    reactCompiler: true,
  },
  extra: {
    ...config.extra,
    ...(projetoEas ? { eas: { projectId: projetoEas } } : {}),
  },
});
