# 0002 · App em React Native com Expo

**Status:** aceita · 12/2026

## Contexto
O público usa principalmente o celular. A notificação "A classificar" precisa de push, e uma versão web ajuda a demonstrar o app por link.

## Decisão
- **Expo** (React Native + TypeScript) com **Expo Router**: um código só para Android, iOS e web.
- **Dados:** TanStack Query para os dados da API e um cliente gerado a partir do OpenAPI do back.
- **EAS:** EAS Build e EAS Submit para as lojas.

## Consequências
- Um código só e push nativo (expo-notifications).
- Publicar nas lojas tem custo: Apple US$ 99 por ano e Google US$ 25 uma vez só. A edição Pessoal não é publicada: o app é instalado pelo Expo Go ou por um build interno do EAS. A publicação fica para a edição Comercial ([0007](0007-uso-proprio-meu-pluggy.md), [0008](0008-duas-edicoes.md)).
- Algumas bibliotecas nativas precisam de um *development build* em vez do Expo Go.
