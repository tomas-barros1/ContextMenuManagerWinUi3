# Testes de regressão

Requer Windows e SDK .NET 11 ou posterior.

```powershell
dotnet test ContextMenuManager.Tests/ContextMenuManager.Tests.csproj
dotnet build ContextMenuManager/ContextMenuManager.csproj
```

Os testes compilam os mesmos serviços usados pela aplicação, sem iniciar o WinUI.
Os testes de Registro usam apenas subchaves exclusivas com GUID sob
`HKCU\Software\ContextMenuManager.Tests`, removidas ao final de cada teste.
Não modificam menus reais nem exigem administrador.

## ShellEx

Cinco casos verificam ativação, desativação, repetição do estado atual e ciclo
desativar/reativar. Também verificam persistência ao reabrir as chaves,
preservação de valores, tipos e subchaves, e remoção da localização anterior.

Os cinco casos falharam com a lógica invertida original e passaram após a correção.
A validação automatizada não substitui um teste manual da interface.

## Proteção de entradas essenciais

Quinze casos verificam configuração segura por padrão, identificação de `open`
sem diferenciar maiúsculas/minúsculas, proteção do GUID de abertura de atalhos,
liberação de entradas comuns, mensagem de bloqueio e desativação explícita da proteção.
Não alteram configurações reais nem entradas essenciais do Windows.

A política é aplicada no modelo antes de desativar ou excluir. Ainda é necessário
validar manualmente a interface: persistência da opção em Configurações, mensagens
de bloqueio e restauração visual do checkbox após uma operação recusada.
Não testar exclusão de entradas essenciais reais.
