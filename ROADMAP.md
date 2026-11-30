# Roadmap de paridade com o ContextMenuManager original

Comparação estática realizada com a antiga codebase `ContextMenuManager-master`, antes de sua remoção. Os itens abaixo não foram validados executando a interface.

Vamos implementar e validar uma etapa por vez. Marcar como concluído somente após implementação e verificação.

## Já disponível

- Dez categorias básicas: arquivos, pastas, diretórios, fundo da pasta, desktop, unidades, todos os objetos, computador, lixeira e bibliotecas.
- Listagem de entradas shell e ShellEx.
- Criação e exclusão de comandos shell.
- Edição de nome, comando, ícone, posição e alguns atributos.
- Pesquisa na lista e idiomas português/inglês.

## Etapa 1 — Correções e segurança

- [x] Corrigir `SetShellExVisible()` em `ContextMenuManager/Models/ShellEntry.cs`: ativar usa `ContextMenuHandlers`; desativar usa `-ContextMenuHandlers`. Lógica extraída para `Services/ShellExVisibility.cs`, com 5 testes de regressão aprovados e build sem avisos/erros.
- [x] Aplicar proteção do verbo `open` também ao desativar e excluir entradas.
- [x] Proteger o handler de abertura de atalhos: GUID `00021401-0000-0000-c000-000000000046`.
- [x] Disponibilizar configuração de proteção de entradas essenciais, habilitada por padrão. Política coberta por 15 testes; build Release aprovado. Validação manual do toggle e dos diálogos ainda pendente.
- [ ] Validar ativação/desativação e persistência após recarregar a lista, usando entradas de teste.

## Etapa 2 — Backup e ferramentas de inspeção

- [x] Exportar entradas shell e ShellEx para `.reg` pelo botão dedicado da lista. Exportação nativa via `reg.exe`, com arquivo temporário e preservação do destino em caso de falha. Cinco testes de integração aprovados; seletor de arquivo e diálogo ainda precisam de validação manual.
- [ ] Backup automático antes de operações destrutivas.
- [ ] Acesso à pasta de backups.
- [ ] Abrir a entrada selecionada no Regedit.
- [ ] Abrir a localização do executável/DLL no Explorer.
- [ ] Abrir propriedades do arquivo associado.
- [ ] Pesquisar informações da entrada na web.
- [ ] Reiniciar o Explorer pela interface, com confirmação.

## Etapa 3 — Submenus e comandos compartilhados

Hoje a aplicação detecta `SubCommands`/`ExtendedSubCommandsKey` e cria um menu múltiplo vazio, mas não permite editar seus filhos. O indicador visual de submenu não possui ação.

- [ ] Abrir e listar subitens.
- [ ] Gerenciar submenus baseados em `SubCommands`.
- [ ] Gerenciar submenus baseados em `ExtendedSubCommandsKey`.
- [ ] Adicionar, editar e remover subitens.
- [ ] Reordenar subitens e inserir separadores.
- [ ] Gerenciar referências compartilhadas sem confundir exclusão da referência com exclusão do comando.
- [ ] Disponibilizar gerenciamento do `CommandStore`.

## Etapa 4 — Menus especiais mais usados

O botão “Novo item” atual cria comandos shell; ele não gerencia o submenu “Novo” do Windows.

- [ ] Gerenciar o submenu **Novo** (`ShellNew`), incluindo modelos de arquivos.
- [ ] Gerenciar **Enviar para**, incluindo criação e edição de atalhos.
- [ ] Gerenciar **Abrir com**.

## Etapa 5 — Tipos de arquivos e análise

- [ ] Categoria para atalhos `.lnk`.
- [ ] Categoria para executáveis `.exe`.
- [ ] Categoria para atalhos UWP.
- [ ] Categoria para tipos desconhecidos.
- [ ] Selecionar extensão personalizada e carregar suas associações.
- [ ] Gerenciar menus por tipo percebido (`PerceivedType`).
- [ ] Gerenciar menus por tipo de diretório.
- [ ] Analisar menus associados a um arquivo ou pasta selecionado.
- [ ] Aceitar arrastar arquivo/pasta para análise.
- [ ] Carregar um caminho personalizado do Registro.

## Etapa 6 — Regras e extensões avançadas

- [ ] Gerenciar handlers de arrastar e soltar (`DragDropHandlers` e seus equivalentes desativados).
- [ ] Gerenciar extensões bloqueadas por GUID.
- [ ] Identificar extensões usando dicionários de informações de GUIDs.
- [ ] Carregar itens/regras UWP não cobertos pela enumeração shell/ShellEx básica.
- [ ] Incluir regras especiais das categorias existentes: personalização de pastas, unidades de rede e propriedades da lixeira.
- [ ] Oferecer catálogo de menus predefinidos para adicionar.
- [ ] Oferecer editor de regras avançadas baseado em dicionários.
- [ ] Revisar tratamento de permissões em chaves protegidas; o original tinha suporte relacionado a TrustedInstaller. Definir uma abordagem segura antes de portar esse comportamento.
- [ ] Completar atributos de entradas, incluindo exibir como desativada quando oculta, quando aplicável.

## Etapa 7 — Outros módulos

- [ ] Gerenciar menu **Win+X**, grupos, atalhos e ordenação.
- [ ] Avaliar se vale portar menus do **Internet Explorer** — recurso legado, não prioritário.

## Etapa 8 — Configurações e manutenção

- [ ] Opção para ocultar entradas desativadas.
- [ ] Opção para manter a janela no topo.
- [ ] Opção para mostrar/ocultar caminhos de arquivos.
- [ ] Configurar abertura de novas instâncias do Regedit/Explorer.
- [ ] Configurar mecanismo de pesquisa na web.
- [ ] Configurações específicas do CommandStore e Win+X, após implementar esses módulos.
- [ ] Atualização do programa.
- [ ] Gerenciamento e atualização de dicionários.
- [ ] Avaliar suporte aos demais idiomas presentes no original.

## Referências da comparação

Na codebase antiga, os principais módulos eram:

- `Controls/ShellList.cs`, `ShellItem.cs`, `ShellExItem.cs`: categorias, operações e proteção.
- `Controls/ShellSubMenuDialog.cs`, `ShellStoreDialog.cs`: submenus e comandos compartilhados.
- `Controls/ShellNewList.cs`, `ShellNewItem.cs`: menu Novo.
- `Controls/SendToList.cs`, `OpenWithList.cs`, `WinXList.cs`: menus especiais.
- `Controls/EnhanceMenusList.cs`, `DetailedEditList.cs`: catálogo e regras avançadas.
- `Controls/GuidBlockedList.cs`, `IEList.cs`: bloqueios e menus legados.
- `Controls/Interfaces/`: exportação, navegação no Registro, arquivos e pesquisa.
- `Controls/AppSettingBox.cs`, `ExplorerRestarter.cs`: configurações e reinício do Explorer.
- `Methods/GuidInfo.cs`, `UwpHelper.cs`, `Updater.cs`, `WinXHasher.cs`: serviços auxiliares.
- `Properties/Resources/Texts/`: dicionários de GUIDs, regras e itens UWP.
- `Properties/Resources/ShellNew/`: modelos de arquivos.

Esses caminhos são referências históricas; a pasta antiga foi removida a pedido. Para futuras adaptações de código ou recursos do original, recuperar a fonte e respeitar sua licença.
