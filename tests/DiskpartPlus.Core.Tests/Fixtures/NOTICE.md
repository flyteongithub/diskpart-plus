# Test images

These are small disk images made on a Mac, used to test the APFS and HFS+ readers against the
real thing rather than images built from the spec.

| File | What it is |
|---|---|
| `apfs.raw.gz` | A bare APFS container with one volume, "apfs_test" |
| `apfs_encrypted.dmg.gz` | A GPT disk with one APFS partition holding an encrypted volume, "SingleVolume" |
| `hfsplus.raw.gz` | A bare HFS+ volume, "hfsplus_test" |

They come from the test data of [dfVFS](https://github.com/log2timeline/dfvfs) (commit
`4f8e06d3d000af7267a38d00243fe90e59ad56ac`), gzipped to save space.

dfVFS is Copyright The dfVFS Project Authors and licensed under the
[Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0).
