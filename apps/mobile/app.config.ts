import type { ConfigContext, ExpoConfig } from 'expo/config';

/**
 * Configuração do app (substitui o app.json).
 *
 * Variantes (docs/decisoes.md #1), escolhidas por APP_VARIANT: cada uma tem nome e identificador próprios,
 * para as duas edições poderem conviver no mesmo celular. A Pessoal é a padrão.
 *
 * Push no Android (docs/decisoes.md #2):
 * - PROJETO_EAS: o "projectId" que o `eas init` mostra. Não é segredo. Sem ele, o app roda sem push.
 * - GOOGLE_SERVICES_JSON: caminho do google-services.json do Firebase. No EAS, vem de uma variável do tipo arquivo;
 *   na máquina, o padrão da Pessoal é ./google-services.json (fora do Git). A Comercial só usa o arquivo da variável
 *   (ambiente preview do EAS): sem ela, o APK sai sem push no Android até o pacote br.com.pragfy entrar no Firebase.
 *
 * Atualizações sem APK novo (EAS Update): o app instalado busca, ao abrir, a última atualização do canal do
 * build ("pessoal", no eas.json) e a aplica na próxima vez que for aberto.
 * - runtimeVersion segue a "version": só recebe atualização um APK com a mesma versão. Ao mudar algo nativo
 *   (biblioteca nativa, plugin, permissão, pacote), suba a "version" e gere um APK novo. Não é "fingerprint"
 *   porque o caminho do google-services.json muda entre o build no EAS e a máquina, e o fingerprint mudaria junto.
 */
const PROJETO_EAS: string | undefined = '8aac628f-f076-4619-93e7-541a17f47702';

const VARIANTES = {
  pessoal: { nome: 'PragFy', pacote: 'br.com.pragfy.pessoal', esquema: 'pragfy' },
  comercial: { nome: 'PragFy', pacote: 'br.com.pragfy', esquema: 'pragfy-comercial' },
} as const;

const variante = VARIANTES[(process.env.APP_VARIANT as keyof typeof VARIANTES) ?? 'pessoal'] ?? VARIANTES.pessoal;
const projetoEas = process.env.EAS_PROJECT_ID ?? PROJETO_EAS;
const googleServices = process.env.GOOGLE_SERVICES_JSON ?? (variante === VARIANTES.pessoal ? './google-services.json' : undefined);

export default ({ config }: ConfigContext): ExpoConfig => ({
  ...config,
  name: variante.nome,
  slug: 'pragfy',
  version: '0.1.0',
  orientation: 'portrait',
  icon: './assets/images/icon.png',
  // Esquema próprio por variante: um link de retorno (de um widget de conexão, por exemplo) abre o app certo quando os dois estão no celular
  scheme: variante.esquema,
  userInterfaceStyle: 'automatic',
  runtimeVersion: { policy: 'appVersion' },
  ...(projetoEas ? { updates: { url: `https://u.expo.dev/${projetoEas}` } } : {}),
  android: {
    package: variante.pacote,
    ...(googleServices ? { googleServicesFile: googleServices } : {}),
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
