# Contributing

Run `dotnet test` before and after your change. The engine (`DiskpartPlus.Core`) tests run anywhere; the app and real diskpart tests need Windows.

Rules, because this tool can erase disks:

- diskpart syntax only lives in `DiskpartScriptBuilder`.
- Never add `noerr`.
- Never loosen the critical disk blocks (Windows, boot, page file or the app's own disk).
- Every safety or validation rule gets a test in `SafetyTests` or `ValidationTests`.
- New issues get a code in `IssueCodes`; tests check the code, not the wording.
- Messages are short, plain English and say what to do next.

Test destructive changes on a throwaway VHDX, never a real disk:

```
diskpart
create vdisk file="C:\Temp\scratch.vhdx" maximum=2048 type=expandable
attach vdisk
```

Translations: copy both `Strings.resx` files (in `src/DiskpartPlus.Core/Localization` and `src/DiskpartPlus.App/Localization`) to `Strings.xx.resx`, translate the values, keep the `{0}` placeholders and add the language to `UiLanguage.Available`.
