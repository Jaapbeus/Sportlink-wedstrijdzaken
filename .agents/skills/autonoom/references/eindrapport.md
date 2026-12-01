# Eindrapport van de autonome cyclus

```
## Autonome cyclus — resultaat

### Fase 0 — Voorbereiding
| PR gemerged | #... |
| Branches opgeruimd | ... |
| main up-to-date | ✅/❌ |
| Deploy-workflow | status van de run, uitslag per job |
| Productie-GUI | resultaat rendercheck of verificatie ontbreekt |

### Fase 0.5 — Security Gate
| Open security issues bij start | #... of geen |
| Opgelost | #... of n.v.t. |
| Geblokkeerd (wacht op eigenaar) | #... of geen |
| Status | ✅ Schoon / ❌ GESTOPT — eigenaar actie vereist |

### Fase 1 — Issues
| Uitgevoerd (klein) | #... |
| Uitgevoerd (groot, --features) | #... of n.v.t. |
| Overgeslagen groot (geen --features) | #... |
| Overgeslagen (wacht op eigenaar) | #... |
| Geblokkeerd | #... |

### Fase 2 — Implementatie
[per issue: wat gedaan, PR-URL, CI-status, gesloten ja/nee]

### Onvoltooid eigen werk
[per issue: reden, behouden branch/worktree, overdracht en eigenaarsbeurt]

### Fase 2b — Hercheck
| Herlus-rondes | n |
| Nieuwe issues gevonden | #... of geen |

### Fase 3 — Sync
| Lokaal = online | ✅/⚠️ |
| Versie consistent | ✅/⚠️ |

### Fase 4 — Volgende toegewezen taak
| Issue, eigen branch/worktree of geen nieuwe opdracht | ... |

### Fase 5 — Debug
| FunctionApp :7094 | ✅/❌ |
| BlazorAdmin :5242 | ✅/❌ |
| Azurite :10000   | ✅/❌ |
```
