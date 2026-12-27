# Digitální podpis – aktuální stav

## Stav projektu

**Aktuální instalační balíčky nejsou digitálně podepisovány v rámci GitHub Actions workflow.**

Workflow sestavuje aplikaci a instalátor, ověřuje vybraná metadata EXE a vytváří kontrolní součet SHA-256. Neobsahuje krok pro Authenticode podepisování ani konfiguraci podpisové služby.

To znamená, že:
- metadata „Gasbyn“ a „Gasbyn Optimizer“ nejsou digitálním podpisem;
- Windows může zobrazit informaci o neznámém vydavateli nebo upozornění SmartScreen;
- kontrolní součet SHA-256 pomáhá ověřit shodu souboru s publikovanou hodnotou, ale nenahrazuje digitální podpis.

## Plán do budoucna

Možnosti podepisování open-source aplikací se mohou měnit. Před zavedením podpisu bude potřeba ověřit aktuální podmínky poskytovatele, oprávněnost projektu, způsob ověření vlastníka a bezpečné předávání instalačních souborů k podpisu.

Případný podpis bude přidán do automatického sestavení až po skutečném schválení a konfiguraci. Do té doby nelze tvrdit, že jsou vydané soubory podepsané.

## Bezpečnostní zásady

- Soukromé klíče, certifikáty a přístupové údaje nikdy nepatří do veřejného repozitáře.
- Podepisování musí probíhat v odděleném a kontrolovaném kroku sestavení.
- Každé vydání musí nadále obsahovat kontrolní součet SHA-256.
- Po zavedení podpisu se tento dokument i návod k ověření instalátoru aktualizují.
