# Changelog

## [1.25.0-beta.3](https://github.com/dborgards/eds-dcf-net/compare/v1.25.0-beta.2...v1.25.0-beta.3) (2026-12-31)

### ✨ Features

* tell a missing baudrate from a stated 250 ([#847](https://github.com/dborgards/eds-dcf-net/issues/847)) ([d81a12a](https://github.com/dborgards/eds-dcf-net/commit/d81a12ac013b645a3905df2e40f806efcb5b6f4a))

## [1.25.0-beta.2](https://github.com/dborgards/eds-dcf-net/compare/v1.25.0-beta.1...v1.25.0-beta.2) (2026-12-31)

### 🐛 Bug Fixes

* reject node-ID 0 for a DCF with an empty NodeID ([#846](https://github.com/dborgards/eds-dcf-net/issues/846)) ([e9335ed](https://github.com/dborgards/eds-dcf-net/commit/e9335eda22877309eeb3d9ff51808dec30b0fcc7))

## [1.25.0-beta.1](https://github.com/dborgards/eds-dcf-net/compare/v1.24.1-beta.1...v1.25.0-beta.1) (2026-12-31)

### ✨ Features

* tell a missing node-ID from a stated 1 ([#845](https://github.com/dborgards/eds-dcf-net/issues/845)) ([eb3d015](https://github.com/dborgards/eds-dcf-net/commit/eb3d01511f6697aeb52d56d1f196cbd9da37ec38)), closes [#844](https://github.com/dborgards/eds-dcf-net/issues/844)

## [1.24.1-beta.1](https://github.com/dborgards/eds-dcf-net/compare/v1.24.0...v1.24.1-beta.1) (2026-12-29)

### 🐛 Bug Fixes

* **checker:** keep inputs whose Windows file IDs collide ([#842](https://github.com/dborgards/eds-dcf-net/issues/842)) ([240cd82](https://github.com/dborgards/eds-dcf-net/commit/240cd8237e186f98825f8836682433f4e5e7e00c)), closes [#840](https://github.com/dborgards/eds-dcf-net/issues/840)

### ⚡ Performance Improvements

* halve the time to update large EDS and DCF files ([#841](https://github.com/dborgards/eds-dcf-net/issues/841)) ([e8b8a1e](https://github.com/dborgards/eds-dcf-net/commit/e8b8a1ec308bb67de41a0dba689c58f7a947d00d))
* update large XDD and XDC files faster ([#843](https://github.com/dborgards/eds-dcf-net/issues/843)) ([7fe5e7a](https://github.com/dborgards/eds-dcf-net/commit/7fe5e7ab3e837872dfe3787a8c00e87efaaadc79))

### 📚 Documentation

* highlight EdsDcf Studio on the MkDocs site ([#838](https://github.com/dborgards/eds-dcf-net/issues/838)) ([4d5a4fc](https://github.com/dborgards/eds-dcf-net/commit/4d5a4fccb6e1ff9388d77d21524b5f5129b77228))

## [1.24.0](https://github.com/dborgards/eds-dcf-net/compare/v1.23.0...v1.24.0) (2026-12-28)

### ✨ Features

* **checker:** detect network conflicts and mismatched bit rates across DCF and XDC files ([#830](https://github.com/dborgards/eds-dcf-net/issues/830)) ([7143397](https://github.com/dborgards/eds-dcf-net/commit/71433977e5dc1a1daa7476ee0e35cac33af6f2c1))
* **checker:** export versioned device JSON snapshots ([#831](https://github.com/dborgards/eds-dcf-net/issues/831)) ([b576c07](https://github.com/dborgards/eds-dcf-net/commit/b576c072c3ac4c81b17aa570f270315d716bf366))

### 🐛 Bug Fixes

* **checker:** include symlinked DCF and XDC files in network scans ([#834](https://github.com/dborgards/eds-dcf-net/issues/834)) ([a2c6756](https://github.com/dborgards/eds-dcf-net/commit/a2c67560659a5de4a20803e489b5a977f03cdb3f))
* **checker:** report inaccessible directories and resolve link targets safely ([#835](https://github.com/dborgards/eds-dcf-net/issues/835)) ([cef4fc1](https://github.com/dborgards/eds-dcf-net/commit/cef4fc198d4d9fe32767e5cf395151ba9755bd2f))
* **checker:** resolve network input links before applying parent segments ([#837](https://github.com/dborgards/eds-dcf-net/issues/837)) ([bb37aba](https://github.com/dborgards/eds-dcf-net/commit/bb37aba121eb3834c4aea50863929874f9c59bd3)), references [#832](https://github.com/dborgards/eds-dcf-net/issues/832)
* **network:** ignore empty communication values without losing explicit zero ([#833](https://github.com/dborgards/eds-dcf-net/issues/833)) ([b6d3d10](https://github.com/dborgards/eds-dcf-net/commit/b6d3d1041f0f2ce8b28f2924763d77fa96e6c681))

## [1.23.0](https://github.com/dborgards/eds-dcf-net/compare/v1.22.0...v1.23.0) (2026-12-26)

### ✨ Features

* evaluate $NODEID formulas with a factor ([#818](https://github.com/dborgards/eds-dcf-net/issues/818)) ([9a6cc77](https://github.com/dborgards/eds-dcf-net/commit/9a6cc7797de2aaa57d097f19872aceaeebc4513b)), closes [#817](https://github.com/dborgards/eds-dcf-net/issues/817)
* rate the changes of a device description for concrete configurations ([#814](https://github.com/dborgards/eds-dcf-net/issues/814)) ([17bf9c3](https://github.com/dborgards/eds-dcf-net/commit/17bf9c385cf63b7e59bb616a92e8adaa80015dd2))
* run PDO test cases against a device description ([#813](https://github.com/dborgards/eds-dcf-net/issues/813)) ([a43a9df](https://github.com/dborgards/eds-dcf-net/commit/a43a9df0d6d1cb6cad0aa7d2ae158fb61964f29f))

### 🐛 Bug Fixes

* **compatibility:** consider all possible unstated node IDs for frame usage ([#825](https://github.com/dborgards/eds-dcf-net/issues/825)) ([4460f3f](https://github.com/dborgards/eds-dcf-net/commit/4460f3fbb79e0660fd0892bd24e90603320c7c46))
* **compatibility:** rate a turned SRDO as broken and an old default of an unstated node as one to review ([#816](https://github.com/dborgards/eds-dcf-net/issues/816)) ([109ff93](https://github.com/dborgards/eds-dcf-net/commit/109ff93198b4b1f284c8835eed54beed0ec82da8))
* **compatibility:** rate mapping changes for all possible node IDs ([#826](https://github.com/dborgards/eds-dcf-net/issues/826)) ([79befa8](https://github.com/dborgards/eds-dcf-net/commit/79befa8c8f74d4b63f9bc176baf9100ee0b91631))
* **pdo:** compare hexadecimal REAL expectations as raw bits ([#824](https://github.com/dborgards/eds-dcf-net/issues/824)) ([1a63b9a](https://github.com/dborgards/eds-dcf-net/commit/1a63b9a902c2b0cc7eaf887662caab902784017e))
* **writer:** preserve compact scalar and implicit defaults during retyping ([#820](https://github.com/dborgards/eds-dcf-net/issues/820)) ([8ae9be8](https://github.com/dborgards/eds-dcf-net/commit/8ae9be8ddb1822e013655d6885ff85580f8897f5))
* **writer:** reconcile compact list overrides across retyping ([#821](https://github.com/dborgards/eds-dcf-net/issues/821)) ([456b5b0](https://github.com/dborgards/eds-dcf-net/commit/456b5b0686fb3b4a9f84ac1c81148088abe7548c))

## [1.22.0](https://github.com/dborgards/eds-dcf-net/compare/v1.21.0...v1.22.0) (2026-12-25)

### ✨ Features

* rate the changes between two revisions of a device description ([#811](https://github.com/dborgards/eds-dcf-net/issues/811)) ([7023593](https://github.com/dborgards/eds-dcf-net/commit/7023593f72df3f2431b4f733d7b5ae3813e18d83))
* **validation:** check a DCF against the EDS it is based on ([#810](https://github.com/dborgards/eds-dcf-net/issues/810)) ([e68f14c](https://github.com/dborgards/eds-dcf-net/commit/e68f14c6d28acb0d8f42468f7f5d84139585fa54))
* **validation:** check the CAN-IDs of COB-IDs for every node-ID ([#809](https://github.com/dborgards/eds-dcf-net/issues/809)) ([ebd7f87](https://github.com/dborgards/eds-dcf-net/commit/ebd7f8720e99eccb9c8f435ebd5b0e840811027b))

### ⚡ Performance Improvements

* update and read large EDS and DCF files faster ([#806](https://github.com/dborgards/eds-dcf-net/issues/806)) ([83b3378](https://github.com/dborgards/eds-dcf-net/commit/83b337806c1d812958419889506b8be2bbf936c9)), closes [#805](https://github.com/dborgards/eds-dcf-net/issues/805)

## [1.21.0](https://github.com/dborgards/eds-dcf-net/compare/v1.20.0...v1.21.0) (2026-12-22)

### ✨ Features

* **ini:** expose writable keys for objects and sub-objects ([#772](https://github.com/dborgards/eds-dcf-net/issues/772)) ([9b22d82](https://github.com/dborgards/eds-dcf-net/commit/9b22d828830f5806b8d85bad0a2db4d3d828f4ab))
* report known cross-format write losses before export ([#775](https://github.com/dborgards/eds-dcf-net/issues/775)) ([15cabfa](https://github.com/dborgards/eds-dcf-net/commit/15cabfad78ccb45908996835f10bcacf0e337416))
* **validation:** expose stable causes alongside rule codes ([#770](https://github.com/dborgards/eds-dcf-net/issues/770)) ([e75851d](https://github.com/dborgards/eds-dcf-net/commit/e75851dbd9e348fdf5858299b9e3a8f6bfef137d))
* **validation:** list the objects a device profile requires or allows ([#787](https://github.com/dborgards/eds-dcf-net/issues/787)) ([86e2b5f](https://github.com/dborgards/eds-dcf-net/commit/86e2b5f7067ad21c6e2d3537a1ca868e7b871318)), closes [#782](https://github.com/dborgards/eds-dcf-net/issues/782)
* **validation:** warn about a vendor-ID of 0 ([29c92ed](https://github.com/dborgards/eds-dcf-net/commit/29c92eda9c690e383d5f0d75bf7bf8f25af45071))
* **validation:** warn about an object mapped twice in one PDO ([#780](https://github.com/dborgards/eds-dcf-net/issues/780)) ([57c0f16](https://github.com/dborgards/eds-dcf-net/commit/57c0f169d1e8ee9b6659a56ddec850fc4938e7ad))
* **xml:** update XDD and XDC text while preserving source formatting ([#771](https://github.com/dborgards/eds-dcf-net/issues/771)) ([d4f2148](https://github.com/dborgards/eds-dcf-net/commit/d4f2148a2941fdb7cea27c7613b64516a8742419))

### 🐛 Bug Fixes

* **ini:** preserve compact member limits and count retained list entries ([#791](https://github.com/dborgards/eds-dcf-net/issues/791)) ([d9d1a28](https://github.com/dborgards/eds-dcf-net/commit/d9d1a284f674773470d036f6d1515a5c0d654fa1))
* **ini:** preserve numeric notation and detect compact member removals ([#777](https://github.com/dborgards/eds-dcf-net/issues/777)) ([8061da2](https://github.com/dborgards/eds-dcf-net/commit/8061da20e0810705ba83a84c8d602bf90fbea787))
* **ini:** remove stale optional values when replacing objects ([#773](https://github.com/dborgards/eds-dcf-net/issues/773)) ([33621c6](https://github.com/dborgards/eds-dcf-net/commit/33621c671211870d2799f499311e68a81d3cc135))
* **validation:** accept const for CiA 401 array counts ([#796](https://github.com/dborgards/eds-dcf-net/issues/796)) ([9a04ff3](https://github.com/dborgards/eds-dcf-net/commit/9a04ff3f88096ac486e880a420bd89e9f6643b7b))
* **validation:** check CiA 406 diagnostic masks and classic encoder timers ([#789](https://github.com/dborgards/eds-dcf-net/issues/789)) ([9529cfa](https://github.com/dborgards/eds-dcf-net/commit/9529cfa463e49732e4ababfb0b308370d6a9bd87))
* **xml:** allow updates of models exported from EDS and DCF ([#795](https://github.com/dborgards/eds-dcf-net/issues/795)) ([e64fa10](https://github.com/dborgards/eds-dcf-net/commit/e64fa10cbf7ce9b389373f69425d514bd0e7c027))
* **xml:** count expanded compact members when writing subNumber ([#774](https://github.com/dborgards/eds-dcf-net/issues/774)) ([6d821c0](https://github.com/dborgards/eds-dcf-net/commit/6d821c0ea7eaab48831efaf3772368a104e4673c))
* **xml:** preserve device identity edits and reject lossy updates ([#790](https://github.com/dborgards/eds-dcf-net/issues/790)) ([6ad13bd](https://github.com/dborgards/eds-dcf-net/commit/6ad13bd87f9d8ec42ae62e5a0906a19387a94ed2))

### 📚 Documentation

* **ini:** UpdateString removes comments directly above deleted sections since 1.21.0-beta.1 ([#786](https://github.com/dborgards/eds-dcf-net/issues/786)) ([686c397](https://github.com/dborgards/eds-dcf-net/commit/686c39720495d4fa88e224c7405c837a5daaa40e))

## [1.20.0](https://github.com/dborgards/eds-dcf-net/compare/v1.19.0...v1.20.0) (2026-12-21)

### ✨ Features

* **mcp:** add edsdcf-mcp, a Model Context Protocol server prototype ([#757](https://github.com/dborgards/eds-dcf-net/issues/757)) ([a14e108](https://github.com/dborgards/eds-dcf-net/commit/a14e108bb6c6d5acd148cc5d224f8e727f81f207))
* **validation:** read the edsdcf-check configuration file in the library ([#756](https://github.com/dborgards/eds-dcf-net/issues/756)) ([78fea35](https://github.com/dborgards/eds-dcf-net/commit/78fea35045614e2d490537d1897da47ec4ac7df0))
* **writers:** update an existing EDS, DCF or CPJ text in place ([#761](https://github.com/dborgards/eds-dcf-net/issues/761)) ([561ceb1](https://github.com/dborgards/eds-dcf-net/commit/561ceb1ecdf11473639745abc865ad278b6f2e3d))

### 🐛 Bug Fixes

* **mcp:** report access for DOMAIN objects ([#760](https://github.com/dborgards/eds-dcf-net/issues/760)) ([65f9176](https://github.com/dborgards/eds-dcf-net/commit/65f917632187ea1a26620a8d4d4f3fe1d646d4e1))
* **validation:** throw FormatException for truncated JSON literals ([#759](https://github.com/dborgards/eds-dcf-net/issues/759)) ([5c55aa9](https://github.com/dborgards/eds-dcf-net/commit/5c55aa9e1cce71e51b3b9d6afd1ddce65afefb8e))

## [1.19.0](https://github.com/dborgards/eds-dcf-net/compare/v1.18.0...v1.19.0) (2026-12-20)

### ✨ Features

* **checker:** add CiA 402 and extend CiA 401 and 408 profile checks ([#743](https://github.com/dborgards/eds-dcf-net/issues/743)) ([3d93667](https://github.com/dborgards/eds-dcf-net/commit/3d93667125a2a154bcca2b1b942784e5152fa0f9)), references [#740](https://github.com/dborgards/eds-dcf-net/issues/740) [#739](https://github.com/dborgards/eds-dcf-net/issues/739)
* **checker:** validate CiA 401 and 408 PDO mapping defaults ([#737](https://github.com/dborgards/eds-dcf-net/issues/737)) ([9937795](https://github.com/dborgards/eds-dcf-net/commit/9937795b3ec408cfbbbac3d402b3abde1014fa51)), references [#730](https://github.com/dborgards/eds-dcf-net/issues/730)
* **checker:** validate CiA 404 and 406 device profiles ([#751](https://github.com/dborgards/eds-dcf-net/issues/751)) ([f1601a6](https://github.com/dborgards/eds-dcf-net/commit/f1601a6d671f105129b2aa0072cd01106343af89))

### 🐛 Bug Fixes

* **checker:** validate the CiA 406-F factory device count even with a DCF override ([#754](https://github.com/dborgards/eds-dcf-net/issues/754)) ([51a6636](https://github.com/dborgards/eds-dcf-net/commit/51a66368939fb4df7fcf5fe9a226f3691d7dba5e))

### 📚 Documentation

* correct conversion guidance, C# examples and generated API references ([dd2343d](https://github.com/dborgards/eds-dcf-net/commit/dd2343d65b588f89adca6849313184bf07786bef))
* generate the API reference from XML comments ([dadc465](https://github.com/dborgards/eds-dcf-net/commit/dadc4652f30d5a9ddf81311a3c4e0189f5a2ce05))
* list openplc-editor-canopen under Used by ([#744](https://github.com/dborgards/eds-dcf-net/issues/744)) ([137afec](https://github.com/dborgards/eds-dcf-net/commit/137afecf58e9a07d53a302c5c5794ceb282e469d))
* publish the MkDocs site at www.eds-dcf.net ([d15a10c](https://github.com/dborgards/eds-dcf-net/commit/d15a10c61d26e1df8a4879b039c7cda5a204234e))
* render architecture Mermaid diagrams on the site ([a27bfc2](https://github.com/dborgards/eds-dcf-net/commit/a27bfc26a9abd4c7cee2b127e382e3a2d80ca500))
* restore the original EdsDcfNet logo and favicon ([5c01807](https://github.com/dborgards/eds-dcf-net/commit/5c018071d77c5c4a329aa4972ff36d6786ca53af))

## [1.18.0](https://github.com/dborgards/eds-dcf-net/compare/v1.17.1...v1.18.0) (2026-12-13)

### ✨ Features

* **checker:** add opt-in CiA 401 profile validation ([#732](https://github.com/dborgards/eds-dcf-net/issues/732)) ([bee829d](https://github.com/dborgards/eds-dcf-net/commit/bee829d52cc73de1f6d5686aa24573a38b118de0))
* **checker:** validate CiA 408 core and process objects ([#734](https://github.com/dborgards/eds-dcf-net/issues/734)) ([28e6863](https://github.com/dborgards/eds-dcf-net/commit/28e6863e21ecb2c86568ec15179b78234458ce08))
* **models:** preserve explicit SRDO mapping declarations ([#733](https://github.com/dborgards/eds-dcf-net/issues/733)) ([8fe65c3](https://github.com/dborgards/eds-dcf-net/commit/8fe65c34361d741798f8fcbc967f014e9991258e))

### 🐛 Bug Fixes

* **checker:** accept boolean PDOMapping spellings in the CiA 401 profile check ([#736](https://github.com/dborgards/eds-dcf-net/issues/736)) ([09cd8da](https://github.com/dborgards/eds-dcf-net/commit/09cd8da23cfdca890f6e5d8b0d4073b8eac1bc0a))

## [1.17.1](https://github.com/dborgards/eds-dcf-net/compare/v1.17.0...v1.17.1) (2026-12-12)

### 🐛 Bug Fixes

* **deps:** patch undici in release tooling ([#721](https://github.com/dborgards/eds-dcf-net/issues/721)) ([ab39837](https://github.com/dborgards/eds-dcf-net/commit/ab39837610b33cd3e679ea8965e72f7e36eea184))
* pack LICENSE with an empty PackagePath ([#724](https://github.com/dborgards/eds-dcf-net/issues/724)) ([307dba9](https://github.com/dborgards/eds-dcf-net/commit/307dba993a7dc87475fb03a5c4ee0fcdf467f2eb))

## [1.17.0](https://github.com/dborgards/eds-dcf-net/compare/v1.16.0...v1.17.0) (2026-11-26)

### ✨ Features

* add public validation rule catalog for INI rules ([ac5f35f](https://github.com/dborgards/eds-dcf-net/commit/ac5f35fef9afd4d4b911014989175d44b65c32a5))
* add severity overrides to CanOpenIniValidator ([ce60f4b](https://github.com/dborgards/eds-dcf-net/commit/ce60f4bf6d79afd40d8d10e69c61414d1eac37b1))
* **checker:** add SARIF output, --format/--output, severity overrides, config file and --list-rules ([431cff0](https://github.com/dborgards/eds-dcf-net/commit/431cff0a64ca62983890d5f96262352b7cc2571d))
* let warnings pass a validated write (CanOpenWriteOptions.AllowWarnings) ([60550ac](https://github.com/dborgards/eds-dcf-net/commit/60550ac6cc6850b70e2432cbf07e72d4f2117d29))
* opt-in CiA 306 DataType default for DOMAIN sub-indexes ([d2dbb56](https://github.com/dborgards/eds-dcf-net/commit/d2dbb56c8657d1dadc42dcc19868e0b2c29b2bfb))
* report reader and model codes in INI validation results ([b0f5f88](https://github.com/dborgards/eds-dcf-net/commit/b0f5f88cd3ca2717e5fa1268f146385d1249ba8b))

### 🐛 Bug Fixes

* **checker:** report --severity errors as such when --config is set ([d8d48ea](https://github.com/dborgards/eds-dcf-net/commit/d8d48ea209c73993b2284bb79ca0e68ecbbd5618))

### 📚 Documentation

* add ADR-9 and update the building block view and technical debt ([3f51ef9](https://github.com/dborgards/eds-dcf-net/commit/3f51ef957b426ac909f0f82b09e3fcb32224c7dd))
* add an edsdcf-check section to the README ([f218d0f](https://github.com/dborgards/eds-dcf-net/commit/f218d0f929cc819138acc3ea82f5f7a6407bcc21))
* **checker:** document formats, config file and the upload-sarif setup ([232ee7f](https://github.com/dborgards/eds-dcf-net/commit/232ee7f1acc83c74ffc624778f8fc539a00550d5))
* clarify SARIF artifact paths with --output ([#709](https://github.com/dborgards/eds-dcf-net/issues/709)) ([c8b87af](https://github.com/dborgards/eds-dcf-net/commit/c8b87af1cbb2c2801c00cd91b24e5bbebc747514))
* close 1.17 documentation gaps ([#708](https://github.com/dborgards/eds-dcf-net/issues/708)) ([f7de0ba](https://github.com/dborgards/eds-dcf-net/commit/f7de0babed614972940d2e80d215aff5dae99881))
* describe rule catalog and severity overrides ([be0ab54](https://github.com/dborgards/eds-dcf-net/commit/be0ab54241644ee8ace7c96287bfeda26d469452))
* describe the two-package release ([dfef4e0](https://github.com/dborgards/eds-dcf-net/commit/dfef4e0edb0db3101eb23f264a2db4559598ff5d))
* list the pre-write validation options in the README ([ab95721](https://github.com/dborgards/eds-dcf-net/commit/ab95721ea463fc0db93c7a0dcfffd7197002e0b4))
* mention reader and model pass options ([f5b67c5](https://github.com/dborgards/eds-dcf-net/commit/f5b67c5b7e8139de55ff58aad798bc81c50b7747))
* update tech stack canvas to SDK 11 ([#704](https://github.com/dborgards/eds-dcf-net/issues/704)) ([f1b94cc](https://github.com/dborgards/eds-dcf-net/commit/f1b94cc1e642e714525fbb4111b15c76213db8d4))

## [1.16.0](https://github.com/dborgards/eds-dcf-net/compare/v1.15.0...v1.16.0) (2026-10-25)

### ✨ Features

* add validation options and sub-object flags ([#671](https://github.com/dborgards/eds-dcf-net/issues/671)) ([340260f](https://github.com/dborgards/eds-dcf-net/commit/340260fbce2e37cae3749da239a91544875fc032))
* expose reusable INI validation rules ([#675](https://github.com/dborgards/eds-dcf-net/issues/675)) ([a0c75af](https://github.com/dborgards/eds-dcf-net/commit/a0c75af8db47074d20a15dc2c91a1d81d87caf6f))
* resolve indirect XDD parameter references ([#670](https://github.com/dborgards/eds-dcf-net/issues/670)) ([d9f854a](https://github.com/dborgards/eds-dcf-net/commit/d9f854a21ea590625304e045228de0ef6c3db67f))
* **xdd:** expose typed device and module profiles ([#676](https://github.com/dborgards/eds-dcf-net/issues/676)) ([a76c24d](https://github.com/dborgards/eds-dcf-net/commit/a76c24d408838826f95a76e753caac9ed54b6f60))

### 🐛 Bug Fixes

* exclude composite defaults from XDD array member projections ([#679](https://github.com/dborgards/eds-dcf-net/issues/679)) ([6aeb77f](https://github.com/dborgards/eds-dcf-net/commit/6aeb77f0a905e78a499465af303c393db53d5096))
* **io:** reject read-only targets and widen tool counts ([#677](https://github.com/dborgards/eds-dcf-net/issues/677)) ([23d7135](https://github.com/dborgards/eds-dcf-net/commit/23d71353e37aae69ce62bd414480e783f4c30907))
* preserve deferred INI and XDD round-trip content ([#669](https://github.com/dborgards/eds-dcf-net/issues/669)) ([1f6d60f](https://github.com/dborgards/eds-dcf-net/commit/1f6d60f896effdc227fdf43ad29db095e90399ce))
* preserve INI section positions and CPJ topology names ([#672](https://github.com/dborgards/eds-dcf-net/issues/672)) ([b7b0f2d](https://github.com/dborgards/eds-dcf-net/commit/b7b0f2de0166c945ae6fad6a88a2280756eb6676))
* preserve XDD content and validate lexical values ([#673](https://github.com/dborgards/eds-dcf-net/issues/673)) ([ea62c1a](https://github.com/dborgards/eds-dcf-net/commit/ea62c1a465306013b37f32ca5c88cf381667bb8f))
* **tools:** confine the plan path of check-plan-order.py to the working directory ([#656](https://github.com/dborgards/eds-dcf-net/issues/656)) ([55f3893](https://github.com/dborgards/eds-dcf-net/commit/55f38935b5d0f4b647b51266cab674461de90c72))

### 📚 Documentation

* consolidate migration and option guides ([#665](https://github.com/dborgards/eds-dcf-net/issues/665)) ([9deb1e9](https://github.com/dborgards/eds-dcf-net/commit/9deb1e9b7be34c299f00d990007d72ca6047f2a8))
* record benchmark baseline ([#668](https://github.com/dborgards/eds-dcf-net/issues/668)) ([49d34a7](https://github.com/dborgards/eds-dcf-net/commit/49d34a7811e5ce1db44c97a2a93f9f83e9e5e1fb))

## [1.15.0](https://github.com/dborgards/eds-dcf-net/compare/v1.14.0...v1.15.0) (2026-10-03)

### ✨ Features

* **cpj:** preserve unknown topology keys and node names without a present flag ([#638](https://github.com/dborgards/eds-dcf-net/issues/638)) ([ff5b1e3](https://github.com/dborgards/eds-dcf-net/commit/ff5b1e3c5453f8030f59fccafdc090014f6c9f8c))
* **eds:** accept PPOffset address-difference tuple per CiA 306-3 ([#609](https://github.com/dborgards/eds-dcf-net/issues/609)) ([1a12e81](https://github.com/dborgards/eds-dcf-net/commit/1a12e8112d0c9ca8fe26dadd41fbf8c1e965c259))
* **eds:** preserve unknown keys of every known section on round-trip ([#608](https://github.com/dborgards/eds-dcf-net/issues/608)) ([7e29c92](https://github.com/dborgards/eds-dcf-net/commit/7e29c925f4a419e31abcfabfa20158cc61c63fc1)), closes [#581](https://github.com/dborgards/eds-dcf-net/issues/581)
* **options:** add encoding option for all formats with ISO-8859-1 read fallback for INI ([82255c7](https://github.com/dborgards/eds-dcf-net/commit/82255c77991923c3cec3051bf369752aa3365483))
* **options:** add NewLine write option ([#624](https://github.com/dborgards/eds-dcf-net/issues/624)) ([c5b7d34](https://github.com/dborgards/eds-dcf-net/commit/c5b7d3497541532b7e93b9e77d37ff62c9840d7e))
* **validation:** add CiA 306-1 list-range, ObjFlags and length rules ([#619](https://github.com/dborgards/eds-dcf-net/issues/619)) ([5908178](https://github.com/dborgards/eds-dcf-net/commit/590817882e07c1cecdf50659ba24e4eb71cd368e)), closes [#581](https://github.com/dborgards/eds-dcf-net/issues/581)
* **validation:** report preserved object-list entries above the counter as an opt-in rule ([#642](https://github.com/dborgards/eds-dcf-net/issues/642)) ([4e9c89c](https://github.com/dborgards/eds-dcf-net/commit/4e9c89c7c62a564dfa2f23738749d547282d6749)), closes [#581](https://github.com/dborgards/eds-dcf-net/issues/581)
* **xdd:** keep free-form fileVersion, accept spec baud rates, treat 1018h as mandatory ([#614](https://github.com/dborgards/eds-dcf-net/issues/614)) ([339b613](https://github.com/dborgards/eds-dcf-net/commit/339b6131c95c4689862e63983bec08d9c2398c95))
* **xdd:** read, keep and write all schema-defined dynamicChannel attributes ([#603](https://github.com/dborgards/eds-dcf-net/issues/603)) ([7b0d68a](https://github.com/dborgards/eds-dcf-net/commit/7b0d68a15df836fcce4bdca8750c2489e0d9c13a))
* **xdd:** resolve uniqueIDRef against application process parameters and keep the reference ([9bea5b7](https://github.com/dborgards/eds-dcf-net/commit/9bea5b70635f090df9451331412b0db8cdc8fbfe))
* **xdd:** round-trip order numbers, versions, comments and CANopen feature flags ([#615](https://github.com/dborgards/eds-dcf-net/issues/615)) ([b91ccd1](https://github.com/dborgards/eds-dcf-net/commit/b91ccd16cee0f008d0910f1c25a5ec4bd7335e5a))

### 🐛 Bug Fixes

* **checker:** continue directory sweep on unreadable files and match reader section precedence ([#611](https://github.com/dborgards/eds-dcf-net/issues/611)) ([12365b8](https://github.com/dborgards/eds-dcf-net/commit/12365b8d827294fec4d6f077fcf80bd90b5440b5))
* **converter:** build a trimmed DCF description when the EDS has no FileName ([#636](https://github.com/dborgards/eds-dcf-net/issues/636)) ([929e747](https://github.com/dborgards/eds-dcf-net/commit/929e747615e09c5ff9eeb269d448c6ec551d925d))
* **converter:** format OCTET_STRING without 0x prefix per CiA 306-1 ([#589](https://github.com/dborgards/eds-dcf-net/issues/589)) ([a585119](https://github.com/dborgards/eds-dcf-net/commit/a585119f6dc2d317740598411992dd46b182a321))
* **cpj:** read Nodes and reject reserved NodeXPresent values ([#623](https://github.com/dborgards/eds-dcf-net/issues/623)) ([dc70372](https://github.com/dborgards/eds-dcf-net/commit/dc703725ced558f0a8313b6227020d8b124dcffc))
* **dcf:** parse commissioning and device-info numbers leniently ([#610](https://github.com/dborgards/eds-dcf-net/issues/610)) ([7f82c48](https://github.com/dborgards/eds-dcf-net/commit/7f82c480cfe5057eac7bea2b1ad4e8b737070ae1)), closes [#581](https://github.com/dborgards/eds-dcf-net/issues/581)
* **eds:** apply CiA 306-1 defaults for ObjectType, EDSVersion, DOMAIN and SubNumber ([#616](https://github.com/dborgards/eds-dcf-net/issues/616)) ([eeb1889](https://github.com/dborgards/eds-dcf-net/commit/eeb1889e86faa655ffd44da5af682b45c7c14f80)), closes [#581](https://github.com/dborgards/eds-dcf-net/issues/581)
* **eds:** apply the CiA 306-1 key matrix to module objects and read compact-list counters leniently ([#641](https://github.com/dborgards/eds-dcf-net/issues/641)) ([7e55a0c](https://github.com/dborgards/eds-dcf-net/commit/7e55a0c5c2d2dc822b7197cf9ce9d0d1a374db63)), closes [#581](https://github.com/dborgards/eds-dcf-net/issues/581)
* **eds:** apply the CiA 306-1 Tab. 7 key matrix when reading and writing objects ([#613](https://github.com/dborgards/eds-dcf-net/issues/613)) ([147c06a](https://github.com/dborgards/eds-dcf-net/commit/147c06ab82fb2243e6802b3f8f39ec9b0f306057)), closes [#581](https://github.com/dborgards/eds-dcf-net/issues/581)
* **eds:** parse and write MxSubExtends, MxSubExt, MxComments and MxFixed sections ([8b283cd](https://github.com/dborgards/eds-dcf-net/commit/8b283cd916a2018b1e637621744d2f98609a3bd4))
* **eds:** parse the remaining counter and version keys leniently ([#640](https://github.com/dborgards/eds-dcf-net/issues/640)) ([efe5ff7](https://github.com/dborgards/eds-dcf-net/commit/efe5ff71150dc77bd95774b934fad0b9bfb2efce)), closes [#581](https://github.com/dborgards/eds-dcf-net/issues/581)
* **eds:** preserve module, companion and sub-object sections the reader does not load ([#639](https://github.com/dborgards/eds-dcf-net/issues/639)) ([6dfafde](https://github.com/dborgards/eds-dcf-net/commit/6dfafde2db5e53ab2f59a54159d7c48456016789)), closes [#581](https://github.com/dborgards/eds-dcf-net/issues/581)
* **eds:** preserve unlisted object sections and report a diagnostic ([#605](https://github.com/dborgards/eds-dcf-net/issues/605)) ([fd48e65](https://github.com/dborgards/eds-dcf-net/commit/fd48e655295075c668632729d74047a05afd34e7))
* **eds:** write file times read from XDD in CiA 306 format ([#625](https://github.com/dborgards/eds-dcf-net/issues/625)) ([66977fc](https://github.com/dborgards/eds-dcf-net/commit/66977fcb539af9882149ec751a9a76574a11b261))
* **ini:** report malformed section headers and align string/stream line numbers ([#591](https://github.com/dborgards/eds-dcf-net/issues/591)) ([79e4b41](https://github.com/dborgards/eds-dcf-net/commit/79e4b41d018c0e98a3a53bf22b1c4a577a06f3bb))
* write through symlinks, keep Unix permissions and reject malformed bytes with explicit encodings ([#655](https://github.com/dborgards/eds-dcf-net/issues/655)) ([f309f99](https://github.com/dborgards/eds-dcf-net/commit/f309f99ee697fff2aa42080f1b8cf053fadaffbb))
* **writer:** keep insertion order of additional sections and keys ([#617](https://github.com/dborgards/eds-dcf-net/issues/617)) ([6d116c4](https://github.com/dborgards/eds-dcf-net/commit/6d116c42c3515c92aeb394d706aa84f2df28b2b6))
* **writer:** reject control characters and separators that break INI round-trip ([e05f129](https://github.com/dborgards/eds-dcf-net/commit/e05f12971bc6dab657eb4ab66a8b9e7096667170))
* **writer:** write files atomically and validate null models ([#593](https://github.com/dborgards/eds-dcf-net/issues/593)) ([06be74a](https://github.com/dborgards/eds-dcf-net/commit/06be74ae2cbeb63214835aa8e97228b4beee45e3))
* **xdd:** accept the unsignedByte lexical space for nodeID and the 100 Kbps baud rate ([#637](https://github.com/dborgards/eds-dcf-net/issues/637)) ([918144b](https://github.com/dborgards/eds-dcf-net/commit/918144bdfbab8b4a7072d957d045312bf66c6b0c)), closes [#581](https://github.com/dborgards/eds-dcf-net/issues/581)
* **xdd:** emit required attributes and write file times as xsd:time ([#612](https://github.com/dborgards/eds-dcf-net/issues/612)) ([c9a6429](https://github.com/dborgards/eds-dcf-net/commit/c9a642996c1cbf31c875601cb14c66ddbfb2e517))
* **xdd:** honor BOM and declared encoding when reading XDD/XDC ([07fa5c4](https://github.com/dborgards/eds-dcf-net/commit/07fa5c41064f8c6f6d175942f5c556b1d52c5d80))
* **xdd:** order enum values and nested parameter groups as the schema requires ([#621](https://github.com/dborgards/eds-dcf-net/issues/621)) ([0be4f85](https://github.com/dborgards/eds-dcf-net/commit/0be4f85fe1762b66b37659733cf91886de161fb4)), closes [#581](https://github.com/dborgards/eds-dcf-net/issues/581)
* **xdd:** place elements in the namespaces required by the CiA 311 schema ([6aaf80e](https://github.com/dborgards/eds-dcf-net/commit/6aaf80e094600510ae78f736743129f74195ae17))
* **xdd:** preserve unmodelled XDD/XDC content and emit a schema-valid DeviceFunction ([#618](https://github.com/dborgards/eds-dcf-net/issues/618)) ([f475f27](https://github.com/dborgards/eds-dcf-net/commit/f475f27af6d74dbc46c89874a99f10839d721b3a)), closes [#581](https://github.com/dborgards/eds-dcf-net/issues/581)
* **xdd:** treat objFlags as four-digit hexBinary ([51f340f](https://github.com/dborgards/eds-dcf-net/commit/51f340ffdc2c83eb9598e576f2442cb992b66d44))

### 📚 Documentation

* add deep review of v1.14.0 and action plan (2026-09-30) ([#578](https://github.com/dborgards/eds-dcf-net/issues/578)) ([029366c](https://github.com/dborgards/eds-dcf-net/commit/029366cd7319c9b6467dd074b444cadca14953b3)), closes [#579](https://github.com/dborgards/eds-dcf-net/issues/579) [#580](https://github.com/dborgards/eds-dcf-net/issues/580) [#579](https://github.com/dborgards/eds-dcf-net/issues/579)
* align copilot instructions and arc42 constraints with the codebase ([#587](https://github.com/dborgards/eds-dcf-net/issues/587)) ([12fc2e8](https://github.com/dborgards/eds-dcf-net/commit/12fc2e8d3f72a5fc9806a623fc43539da5119226))
* **examples:** read sample file and cover CPJ, XDD, XDC, async and strict mode ([#588](https://github.com/dborgards/eds-dcf-net/issues/588)) ([50d87e0](https://github.com/dborgards/eds-dcf-net/commit/50d87e0a7a621a16a1c52d752d8799db2dab7d17))
* fix tech-stack canvas, technical-debt list and detail drifts ([#622](https://github.com/dborgards/eds-dcf-net/issues/622)) ([d6413d1](https://github.com/dborgards/eds-dcf-net/commit/d6413d117046fdf74f33c3182032f5566dac8c5b))
* mention FileVersionText, the squash merge rule and the WriteException base ([#635](https://github.com/dborgards/eds-dcf-net/issues/635)) ([6e6fc9e](https://github.com/dborgards/eds-dcf-net/commit/6e6fc9e4814be629827dad486e3adaf4e36c47e7))
* **plan:** mark all work packages as merged and record implementation notes ([#628](https://github.com/dborgards/eds-dcf-net/issues/628)) ([17a6b1c](https://github.com/dborgards/eds-dcf-net/commit/17a6b1c73ba7097276a8c4007c4ce880784e6428))
* **plan:** record maintainer decisions and the tracking issue ([#586](https://github.com/dborgards/eds-dcf-net/issues/586)) ([c931e4e](https://github.com/dborgards/eds-dcf-net/commit/c931e4eef606503e165aab800af5950bed8ec16d))
* **plan:** record merged work packages of waves 1-5 in the status table ([#607](https://github.com/dborgards/eds-dcf-net/issues/607)) ([61e7424](https://github.com/dborgards/eds-dcf-net/commit/61e742400cb06206e907589e3e8b858342beb8e4))
* **plan:** record the follow-up packages from the tracking issue ([#643](https://github.com/dborgards/eds-dcf-net/issues/643)) ([82d8a28](https://github.com/dborgards/eds-dcf-net/commit/82d8a28a273a0fd3f18b57769912f3169d13ce96))
* state CiA 306/311 support as documented subset ([#620](https://github.com/dborgards/eds-dcf-net/issues/620)) ([9cb8bc8](https://github.com/dborgards/eds-dcf-net/commit/9cb8bc8d88cc46c6bfa5f97401eeb635e3a8b638))

## [1.14.0](https://github.com/dborgards/eds-dcf-net/compare/v1.13.0...v1.14.0) (2026-09-26)

### ✨ Features

* CiA 306 conformance fixes for DCF writer, $NODEID formulas, reader, fixtures and validator ([#564](https://github.com/dborgards/eds-dcf-net/issues/564)) ([22a3239](https://github.com/dborgards/eds-dcf-net/commit/22a323933d8ecab014a25a116895dbd01f27dfb2)), closes [#559](https://github.com/dborgards/eds-dcf-net/issues/559) [#560](https://github.com/dborgards/eds-dcf-net/issues/560) [#561](https://github.com/dborgards/eds-dcf-net/issues/561) [#563](https://github.com/dborgards/eds-dcf-net/issues/563) [#562](https://github.com/dborgards/eds-dcf-net/issues/562) [#562](https://github.com/dborgards/eds-dcf-net/issues/562) [#562](https://github.com/dborgards/eds-dcf-net/issues/562)

### 🐛 Bug Fixes

* **checker:** accept short object indexes and flag padded subs ([f05fa57](https://github.com/dborgards/eds-dcf-net/commit/f05fa573f69cfc341f7bda189cee4db8618d48d2))
* **checker:** reject orphan padded auxiliary sections ([#576](https://github.com/dborgards/eds-dcf-net/issues/576)) ([c806ae1](https://github.com/dborgards/eds-dcf-net/commit/c806ae15939828d037cd315da2238c46d9d0cb19))
* **checker:** reject zero-padded object and compact-value names ([#571](https://github.com/dborgards/eds-dcf-net/issues/571)) ([51e4ea9](https://github.com/dborgards/eds-dcf-net/commit/51e4ea9444ffd19203df758910da60f4c41ef37f))
* **checker:** report discarded DCF values on padded and expanded objects ([#575](https://github.com/dborgards/eds-dcf-net/issues/575)) ([c941b46](https://github.com/dborgards/eds-dcf-net/commit/c941b467035ea9efedffab6d301104bd95fa4838))
* **checker:** report orphaned DCF compact values ([#574](https://github.com/dborgards/eds-dcf-net/issues/574)) ([d0d28d7](https://github.com/dborgards/eds-dcf-net/commit/d0d28d7b7c85b141ff6f6a1c847a106ca4f84dbe))
* keep objects when lenient EDS/DCF reads hit malformed numeric keys ([#568](https://github.com/dborgards/eds-dcf-net/issues/568)) ([1afaa5b](https://github.com/dborgards/eds-dcf-net/commit/1afaa5bc789b0bfd7d2ed1f97723d00c253ca1e0))
* padded section names and dictionary key equality ([#572](https://github.com/dborgards/eds-dcf-net/issues/572)) ([83b6074](https://github.com/dborgards/eds-dcf-net/commit/83b60748002edc4adc88c50fcb084796751b27dc))
* require mandatory entries on DEFSTRUCT members ([#573](https://github.com/dborgards/eds-dcf-net/issues/573)) ([e885be5](https://github.com/dborgards/eds-dcf-net/commit/e885be5c195b34d38dbf07edc1dcf4cc6829c9de))

## [1.13.0](https://github.com/dborgards/eds-dcf-net/compare/v1.12.2...v1.13.0) (2026-09-20)

### ⚠ BREAKING CHANGES

* **release:** intent" step - the apicompat gate's hand-rolled
reimplementation of the same detection logic - and updated
CONTRIBUTING.md's description of both mechanisms.

Verified with jq against: the incident text (no longer matches), a
real footer and a `feat!:`/`breaking:` header (still match), and every
commit since v1.12.2 (no other line in that range matches the
tightened pattern, so the next run correctly plans no release instead
of a Major one).

### ✨ Features

* **build:** strong-name EdsDcfNet ([#535](https://github.com/dborgards/eds-dcf-net/issues/535)) ([35b2bca](https://github.com/dborgards/eds-dcf-net/commit/35b2bca91f25ee1fd72497b1e6f8c6a3e65e4355)), closes [#528](https://github.com/dborgards/eds-dcf-net/issues/528) [#528](https://github.com/dborgards/eds-dcf-net/issues/528) [#528](https://github.com/dborgards/eds-dcf-net/issues/528)
* expose CANopen data-type and object-type metadata (bit lengths, constants) ([#538](https://github.com/dborgards/eds-dcf-net/issues/538)) ([c6fb3fc](https://github.com/dborgards/eds-dcf-net/commit/c6fb3fce5e08ae2d72494f677320076855261ff2)), closes [#524](https://github.com/dborgards/eds-dcf-net/issues/524) [#524](https://github.com/dborgards/eds-dcf-net/issues/524) [#524](https://github.com/dborgards/eds-dcf-net/issues/524)
* parse-diagnostics channel — report lenient-mode repairs ([#523](https://github.com/dborgards/eds-dcf-net/issues/523)) ([#541](https://github.com/dborgards/eds-dcf-net/issues/541)) ([776bfd1](https://github.com/dborgards/eds-dcf-net/commit/776bfd11a7ebd1a1b258a82e1dc6ba0c99903c76))

### 🐛 Bug Fixes

* accept hex boolean tokens 0x0/0x1 in ParseBoolean ([#543](https://github.com/dborgards/eds-dcf-net/issues/543)) ([#544](https://github.com/dborgards/eds-dcf-net/issues/544)) ([c288872](https://github.com/dborgards/eds-dcf-net/commit/c288872462c306d89c2dbc82462320a61a0344d9))
* **release:** drop bare BREAKING keyword to stop false-positive major bumps ([#540](https://github.com/dborgards/eds-dcf-net/issues/540)) ([fffcb2c](https://github.com/dborgards/eds-dcf-net/commit/fffcb2c8f20cada2a7964aa3f280c1bebcc2f248))
* stop changelog title duplication and deduplicate CHANGELOG.md ([#545](https://github.com/dborgards/eds-dcf-net/issues/545)) ([#550](https://github.com/dborgards/eds-dcf-net/issues/550)) ([0ab0a69](https://github.com/dborgards/eds-dcf-net/commit/0ab0a699466d6d5788cfb308a0e86833034cff7a)), closes [#540](https://github.com/dborgards/eds-dcf-net/issues/540)

### 📚 Documentation

* align architecture docs, remarks, examples, README with 1.13 surface ([#547](https://github.com/dborgards/eds-dcf-net/issues/547)) ([#552](https://github.com/dborgards/eds-dcf-net/issues/552)) ([ed5d1cd](https://github.com/dborgards/eds-dcf-net/commit/ed5d1cd1ed058b751adca522b460662e955aa281)), closes [#452](https://github.com/dborgards/eds-dcf-net/issues/452)
* document and test the thread-safety contract of the entry points ([#531](https://github.com/dborgards/eds-dcf-net/issues/531)) ([2a3df13](https://github.com/dborgards/eds-dcf-net/commit/2a3df13318a1202c6c21ab40ca09b6bb42e51c3c)), closes [#527](https://github.com/dborgards/eds-dcf-net/issues/527) [#527](https://github.com/dborgards/eds-dcf-net/issues/527)
* document CanOpenDataType metadata API in README ([#549](https://github.com/dborgards/eds-dcf-net/issues/549)) ([a32257f](https://github.com/dborgards/eds-dcf-net/commit/a32257fd5269680f2bbf548a0c1f12a1ae61fd3c)), closes [#538](https://github.com/dborgards/eds-dcf-net/issues/538)
* replace duplicated datatype-metadata paragraph with cross-reference ([#553](https://github.com/dborgards/eds-dcf-net/issues/553)) ([88f4956](https://github.com/dborgards/eds-dcf-net/commit/88f4956e905617eb85a5161905a085d8265e9890)), closes [#552](https://github.com/dborgards/eds-dcf-net/issues/552) [#549](https://github.com/dborgards/eds-dcf-net/issues/549)

## [1.12.2](https://github.com/dborgards/eds-dcf-net/compare/v1.12.1...v1.12.2) (2026-09-19)

### 🐛 Bug Fixes

* **ci:** restore undici 8.10.2 in package-lock.json ([#519](https://github.com/dborgards/eds-dcf-net/issues/519)) ([8efbf0c](https://github.com/dborgards/eds-dcf-net/commit/8efbf0c664f8ca4df3dc8d0cb1728da1884b3a58)), closes [#515](https://github.com/dborgards/eds-dcf-net/issues/515) [#516](https://github.com/dborgards/eds-dcf-net/issues/516) [#517](https://github.com/dborgards/eds-dcf-net/issues/517) [#518](https://github.com/dborgards/eds-dcf-net/issues/518) [502/#506](https://github.com/502/eds-dcf-net/issues/506)
* **ci:** verify the previous release on every run (observe-only by default) ([#513](https://github.com/dborgards/eds-dcf-net/issues/513)) ([cd519ba](https://github.com/dborgards/eds-dcf-net/commit/cd519badb4f39e222d14ff6c3f5de5089b9b1df5))
* **deps:** bump js-yaml to 4.3.2 to fix CPU DoS (CVE-2026-84375) ([#521](https://github.com/dborgards/eds-dcf-net/issues/521)) ([5bf8ee5](https://github.com/dborgards/eds-dcf-net/commit/5bf8ee5afa02d0b4499bb9445e43540a8e3d556e))

## [1.12.1](https://github.com/dborgards/eds-dcf-net/compare/v1.12.0...v1.12.1) (2026-08-14)

### 🐛 Bug Fixes

* **ci:** do not fail release repair on locked git worktrees ([#509](https://github.com/dborgards/eds-dcf-net/issues/509)) ([33096a3](https://github.com/dborgards/eds-dcf-net/commit/33096a3686d7c2051a3c228121526e479906508f))
* **ci:** finish NuGet and GitHub publish after notes push failure ([#508](https://github.com/dborgards/eds-dcf-net/issues/508)) ([ff7acfb](https://github.com/dborgards/eds-dcf-net/commit/ff7acfb10a28ea21e7edefd3f938446678e2c320))
* **ci:** harden the release repair path against silent failure ([#512](https://github.com/dborgards/eds-dcf-net/issues/512)) ([6a501d5](https://github.com/dborgards/eds-dcf-net/commit/6a501d54f8ed0cb5e30450b1679206e3446f116e))
* **ci:** restore undici 8.10.0 in package-lock.json ([#506](https://github.com/dborgards/eds-dcf-net/issues/506)) ([a0719c1](https://github.com/dborgards/eds-dcf-net/commit/a0719c1002f5d01a83c86cdd675141c4162531a7)), closes [#502](https://github.com/dborgards/eds-dcf-net/issues/502)
* **ci:** resume incomplete GitHub releases during release repair ([#511](https://github.com/dborgards/eds-dcf-net/issues/511)) ([55b1e1a](https://github.com/dborgards/eds-dcf-net/commit/55b1e1a17fdd5dd7d404ce7d07e97983abff2bb1))
* **ci:** tolerate semantic-release git-notes push failures ([#507](https://github.com/dborgards/eds-dcf-net/issues/507)) ([e3308c4](https://github.com/dborgards/eds-dcf-net/commit/e3308c4c3746df915629b57dd8123d8281126454))

## [1.12.0](https://github.com/dborgards/eds-dcf-net/compare/v1.11.1...v1.12.0) (2026-08-08)

### ✨ Features

* enforce StrictParsing for boolean and access-type tokens ([#453](https://github.com/dborgards/eds-dcf-net/issues/453)) ([97d3476](https://github.com/dborgards/eds-dcf-net/commit/97d34768e1a73ace015c2c41df0aee4f21815495))

### 🐛 Bug Fixes

* **ci:** push explicit nupkg path on Windows release ([#480](https://github.com/dborgards/eds-dcf-net/issues/480)) ([d33b90b](https://github.com/dborgards/eds-dcf-net/commit/d33b90b76179a302b7ecbe330bc57b5d35d7385c))
* **ci:** use -p:PackageVersion for Windows Git Bash pack ([#479](https://github.com/dborgards/eds-dcf-net/issues/479)) ([78ce02a](https://github.com/dborgards/eds-dcf-net/commit/78ce02adeef19930d4c07d656937e877ef756fff))
* **converter:** honor StrictParsing for CPJ ParsePresentFlag ([#475](https://github.com/dborgards/eds-dcf-net/issues/475)) ([982a656](https://github.com/dborgards/eds-dcf-net/commit/982a65614ee0507e6b4935f70fb64c930faffb0c)), closes [#466](https://github.com/dborgards/eds-dcf-net/issues/466)
* **cpj:** accept boolean and short-hex NodeNPresent tokens ([#440](https://github.com/dborgards/eds-dcf-net/issues/440)) ([3f97583](https://github.com/dborgards/eds-dcf-net/commit/3f97583cf65e8f1a5c363975e7ae47853ff0a7f4)), closes [#416](https://github.com/dborgards/eds-dcf-net/issues/416)
* **dcf:** reject out-of-range NodeId on write ([#437](https://github.com/dborgards/eds-dcf-net/issues/437)) ([7b27957](https://github.com/dborgards/eds-dcf-net/commit/7b279571161a5f3c39c7ca8f2b0ae851e8e98e97))
* emit and validate SubNumber when sub-objects exist ([#487](https://github.com/dborgards/eds-dcf-net/issues/487)) ([#492](https://github.com/dborgards/eds-dcf-net/issues/492)) ([5cfb62e](https://github.com/dborgards/eds-dcf-net/commit/5cfb62e251b84b589ff2fb46736a5fa2352a914d))
* enforce MaxInputSize while reading file-based inputs (TOCTOU) ([#417](https://github.com/dborgards/eds-dcf-net/issues/417)) ([04be586](https://github.com/dborgards/eds-dcf-net/commit/04be58678ffe05798a66aafce385af397408511a)), closes [#401](https://github.com/dborgards/eds-dcf-net/issues/401)
* **npm-cli-stub:** avoid unescaped shell argv on Windows .cmd targets ([#432](https://github.com/dborgards/eds-dcf-net/issues/432)) ([1eef0c7](https://github.com/dborgards/eds-dcf-net/commit/1eef0c73f2637324ae99710e5bdc45987a836f8b)), closes [#404](https://github.com/dborgards/eds-dcf-net/issues/404)
* **npm-cli-stub:** self-shim detection when install path has spaces ([#430](https://github.com/dborgards/eds-dcf-net/issues/430)) ([899a936](https://github.com/dborgards/eds-dcf-net/commit/899a9362c3fdf8b448ad2bc200d80aea1ceda6b9)), closes [#403](https://github.com/dborgards/eds-dcf-net/issues/403)
* **parser:** attribute FileVersion errors and accept major/minor forms ([#459](https://github.com/dborgards/eds-dcf-net/issues/459)) ([1cb64e3](https://github.com/dborgards/eds-dcf-net/commit/1cb64e32516405c1b971cc14d5f54253523e8da0)), closes [#458](https://github.com/dborgards/eds-dcf-net/issues/458)
* **parser:** avoid ByteLimitingStream overflow at long.MaxValue ([#495](https://github.com/dborgards/eds-dcf-net/issues/495)) ([d4acb61](https://github.com/dborgards/eds-dcf-net/commit/d4acb617b1d6aca43f96ad39b0f392ee3977041e))
* **parser:** honor StrictParsing for ApplicationProcess numeric attrs ([#484](https://github.com/dborgards/eds-dcf-net/issues/484)) ([#489](https://github.com/dborgards/eds-dcf-net/issues/489)) ([11ab647](https://github.com/dborgards/eds-dcf-net/commit/11ab647141d9c6446ef7a22553bec4b4a924d4c9))
* **parser:** honor StrictParsing for XDD accessType and XML bools ([#463](https://github.com/dborgards/eds-dcf-net/issues/463)) ([#472](https://github.com/dborgards/eds-dcf-net/issues/472)) ([1fe8d41](https://github.com/dborgards/eds-dcf-net/commit/1fe8d41d232b511ae848f18b14de29598e59297a))
* **parser:** opt-in StrictParsing for duplicate INI keys ([#413](https://github.com/dborgards/eds-dcf-net/issues/413)) ([#443](https://github.com/dborgards/eds-dcf-net/issues/443)) ([4917622](https://github.com/dborgards/eds-dcf-net/commit/49176227a2ba414de92f9141411a15a868bea87d))
* **parser:** parse FileVersion/FileRevision as decimal like XDD ([#467](https://github.com/dborgards/eds-dcf-net/issues/467)) ([#476](https://github.com/dborgards/eds-dcf-net/issues/476)) ([384f9e7](https://github.com/dborgards/eds-dcf-net/commit/384f9e7b9ca49d1e4e23b041e362c03cafbd3398))
* **parser:** reject duplicate XDD ProfileBody xsi:types under StrictParsing ([#486](https://github.com/dborgards/eds-dcf-net/issues/486)) ([#491](https://github.com/dborgards/eds-dcf-net/issues/491)) ([504ee86](https://github.com/dborgards/eds-dcf-net/commit/504ee86c12805f541deda9edf9a8b97e2ef07af5))
* **parser:** reject malformed DummyUsage under StrictParsing ([#485](https://github.com/dborgards/eds-dcf-net/issues/485)) ([#490](https://github.com/dborgards/eds-dcf-net/issues/490)) ([aaa83ff](https://github.com/dborgards/eds-dcf-net/commit/aaa83ff9e59bf9f61f37fa22fd15590de93f7871))
* **parser:** reject malformed XDD numeric attributes under StrictParsing ([#465](https://github.com/dborgards/eds-dcf-net/issues/465)) ([#474](https://github.com/dborgards/eds-dcf-net/issues/474)) ([4806de2](https://github.com/dborgards/eds-dcf-net/commit/4806de2ede83014a4c3e8c6e373d45d1a8efe3f1))
* **parser:** reject missing XDD index/objectType under StrictParsing ([#464](https://github.com/dborgards/eds-dcf-net/issues/464)) ([#473](https://github.com/dborgards/eds-dcf-net/issues/473)) ([4adbb6e](https://github.com/dborgards/eds-dcf-net/commit/4adbb6e6203081450e774afe26a0baae51b54046))
* **parsers:** require hex sub-index in IsSubObjectSection ([#412](https://github.com/dborgards/eds-dcf-net/issues/412)) ([#439](https://github.com/dborgards/eds-dcf-net/issues/439)) ([2849984](https://github.com/dborgards/eds-dcf-net/commit/28499842b0c4ffff1d1089169c958d10764b9dba))
* **parsers:** synthesize CompactSubObj sub-objects from parent template ([#433](https://github.com/dborgards/eds-dcf-net/issues/433)) ([71b1980](https://github.com/dborgards/eds-dcf-net/commit/71b19801b7bff434df79ee2bcd4b1c9b640d9329)), closes [#434](https://github.com/dborgards/eds-dcf-net/issues/434)
* **xdc:** gate deviceCommissioning write on IsOmitted semantics ([#435](https://github.com/dborgards/eds-dcf-net/issues/435)) ([fdf5e4a](https://github.com/dborgards/eds-dcf-net/commit/fdf5e4a059b9fc798f262a2c99fa33493c090b79))
* **xdd:** reject unknown baud rates under StrictParsing ([#414](https://github.com/dborgards/eds-dcf-net/issues/414)) ([#444](https://github.com/dborgards/eds-dcf-net/issues/444)) ([7603c4d](https://github.com/dborgards/eds-dcf-net/commit/7603c4df4aa5cb6c16d894926428eb005ccdea23))
* **xdd:** throw on malformed ParseHexDataType/ParseHexId input ([#436](https://github.com/dborgards/eds-dcf-net/issues/436)) ([8d7ad8d](https://github.com/dborgards/eds-dcf-net/commit/8d7ad8dfabcc9d950d387d3b259a28fd4ca09077))
* **xdd:** whitelist PDOmapping tokens and preserve CiA 311 modes ([#438](https://github.com/dborgards/eds-dcf-net/issues/438)) ([dc50ae6](https://github.com/dborgards/eds-dcf-net/commit/dc50ae63a6df5d3273f56e3699d4dfecde49554f))

### 📚 Documentation

* align README Obsolete guidance with CanOpenFile attributes ([#452](https://github.com/dborgards/eds-dcf-net/issues/452)) ([ed2639f](https://github.com/dborgards/eds-dcf-net/commit/ed2639f22a395be49c9b0fd24a23ea85af785ed8))
* align StrictParsing coverage docs and remove stale issue refs ([#468](https://github.com/dborgards/eds-dcf-net/issues/468)) ([#477](https://github.com/dborgards/eds-dcf-net/issues/477)) ([2ee7091](https://github.com/dborgards/eds-dcf-net/commit/2ee7091515f25321636e71aa11c878ea071096ad)), closes [428/#416](https://github.com/428/eds-dcf-net/issues/416) [#467](https://github.com/dborgards/eds-dcf-net/issues/467)
* **converter:** document leading-zero octal decision ([#411](https://github.com/dborgards/eds-dcf-net/issues/411)) ([#445](https://github.com/dborgards/eds-dcf-net/issues/445)) ([c1a64be](https://github.com/dborgards/eds-dcf-net/commit/c1a64bed06bf10f246f6ddbfe4a94870d30096da))
* document XDC omission of DCF-only commissioning fields ([#488](https://github.com/dborgards/eds-dcf-net/issues/488)) ([#493](https://github.com/dborgards/eds-dcf-net/issues/493)) ([97c3179](https://github.com/dborgards/eds-dcf-net/commit/97c3179dbb690555f21fd31d1fbbba8988ff6256))
* **release:** correct SPDX SBOM asset provenance label ([#450](https://github.com/dborgards/eds-dcf-net/issues/450)) ([3b12bbc](https://github.com/dborgards/eds-dcf-net/commit/3b12bbc922d6db2f673067ecc8233c349505d207))
* require boundary/regression matrix in PR template ([#451](https://github.com/dborgards/eds-dcf-net/issues/451)) ([da500f9](https://github.com/dborgards/eds-dcf-net/commit/da500f996aa8876b4401efee7ffe1edf61e5a851))
* **xdd:** clarify AdditionalSections is not ProfileBody round-trip ([#415](https://github.com/dborgards/eds-dcf-net/issues/415)) ([#441](https://github.com/dborgards/eds-dcf-net/issues/441)) ([fc97b84](https://github.com/dborgards/eds-dcf-net/commit/fc97b84ea5f42c1290e8cbeeb528c47e0c63e0d0))

## [1.11.1](https://github.com/dborgards/eds-dcf-net/compare/v1.11.0...v1.11.1) (2026-08-01)

### 🐛 Bug Fixes

* **deps:** clear brace-expansion/tar advisories via npm CLI stub ([#399](https://github.com/dborgards/eds-dcf-net/issues/399)) ([7b2f873](https://github.com/dborgards/eds-dcf-net/commit/7b2f873954fcc3593af739a45bd67c2075695704)), closes [#396](https://github.com/dborgards/eds-dcf-net/issues/396)
* limit XML nesting depth in SecureXmlParser ([#395](https://github.com/dborgards/eds-dcf-net/issues/395)) ([#398](https://github.com/dborgards/eds-dcf-net/issues/398)) ([adc4d87](https://github.com/dborgards/eds-dcf-net/commit/adc4d87fac3fa1b86d133f753ee10b347816c5d3))

## [1.11.0](https://github.com/dborgards/eds-dcf-net/compare/v1.10.2...v1.11.0) (2026-08-01)

### ✨ Features

* typed Object Dictionary value access and OD documentation ([#392](https://github.com/dborgards/eds-dcf-net/issues/392)) ([b75cd2b](https://github.com/dborgards/eds-dcf-net/commit/b75cd2b723bcab02e76257aa274b7803ff169edb))

### 🐛 Bug Fixes

* reject non-finite REAL32/REAL64 values in typed OD conversion ([#394](https://github.com/dborgards/eds-dcf-net/issues/394)) ([8711913](https://github.com/dborgards/eds-dcf-net/commit/87119134003e21c16701a9fac99b95c91b82a416))

## [1.10.2](https://github.com/dborgards/eds-dcf-net/compare/v1.10.1...v1.10.2) (2026-08-01)

### 🐛 Bug Fixes

* **deps:** pin conventional-changelog-conventionalcommits to v9 ([e6c4476](https://github.com/dborgards/eds-dcf-net/commit/e6c44762bc82893c8d424021fac344187c31e5c8))

## [1.10.1](https://github.com/dborgards/eds-dcf-net/compare/v1.10.0...v1.10.1) (2026-08-01)

### 🐛 Bug Fixes

* **deps:** update vulnerable npm dependencies ([e178342](https://github.com/dborgards/eds-dcf-net/commit/e1783429efd5bde6b1f68d4cb33d87f0a16d5fca))

## [1.10.0](https://github.com/dborgards/eds-dcf-net/compare/v1.9.2...v1.10.0) (2026-07-14)

### ✨ Features

* **api:** expose CanOpenNodeId constants and range helper publicly ([#346](https://github.com/dborgards/eds-dcf-net/issues/346)) ([88136bb](https://github.com/dborgards/eds-dcf-net/commit/88136bbc315576a805987cd622f9aaaa5f607d16)), closes [#333](https://github.com/dborgards/eds-dcf-net/issues/333)
* **validation:** async validation with cooperative cancellation ([#356](https://github.com/dborgards/eds-dcf-net/issues/356)) ([f49a23d](https://github.com/dborgards/eds-dcf-net/commit/f49a23de83bb0b207dc450720cb302f124f87d94)), closes [#326](https://github.com/dborgards/eds-dcf-net/issues/326)

### 🐛 Bug Fixes

* **api:** remove [Obsolete] from CanOpenReaderBase members without public replacement ([#362](https://github.com/dborgards/eds-dcf-net/issues/362)) ([#382](https://github.com/dborgards/eds-dcf-net/issues/382)) ([8691d61](https://github.com/dborgards/eds-dcf-net/commit/8691d61cfa93fa0afe5445abf03ab354cf84c04b))
* **api:** restore 1.9.x constructor behavior for null delegates ([#358](https://github.com/dborgards/eds-dcf-net/issues/358)) ([#379](https://github.com/dborgards/eds-dcf-net/issues/379)) ([490fd45](https://github.com/dborgards/eds-dcf-net/commit/490fd45e4ccb5222c2a1dbfb9a7884bc023e1afe))
* run legacy async write validation synchronously on caller thread ([#373](https://github.com/dborgards/eds-dcf-net/issues/373)) ([4577ddc](https://github.com/dborgards/eds-dcf-net/commit/4577ddcb4f6b486f07a5b45b77b3a6f4114977d1)), closes [#361](https://github.com/dborgards/eds-dcf-net/issues/361)
* throw ArgumentNullException for null model in write guard ([#367](https://github.com/dborgards/eds-dcf-net/issues/367)) ([417f941](https://github.com/dborgards/eds-dcf-net/commit/417f9413ec9c7d48595f398e55a3c91e26efcd90))
* **validation:** restore sync/async validation parity for external subclasses ([#357](https://github.com/dborgards/eds-dcf-net/issues/357)) ([#380](https://github.com/dborgards/eds-dcf-net/issues/380)) ([2abcd7d](https://github.com/dborgards/eds-dcf-net/commit/2abcd7da5479c1e1dc01b929ef20614c9b0be007))
* **validation:** restore synchronous validation exceptions for async writes ([#359](https://github.com/dborgards/eds-dcf-net/issues/359)) ([#381](https://github.com/dborgards/eds-dcf-net/issues/381)) ([699c0d9](https://github.com/dborgards/eds-dcf-net/commit/699c0d9741a1f8309ba16fdc1c4efdaa8e594c86)), closes [#380](https://github.com/dborgards/eds-dcf-net/issues/380) [#380](https://github.com/dborgards/eds-dcf-net/issues/380) [#380](https://github.com/dborgards/eds-dcf-net/issues/380)

### ⏪ Reverts

* Revert "fix(validation): restore synchronous validation exceptions for async writes ([#359](https://github.com/dborgards/eds-dcf-net/issues/359))" ([#383](https://github.com/dborgards/eds-dcf-net/issues/383)) ([e3ff1fc](https://github.com/dborgards/eds-dcf-net/commit/e3ff1fc6ee1a73c63905bc16065565b88dea6174)), closes [#380](https://github.com/dborgards/eds-dcf-net/issues/380)

### 📚 Documentation

* add boundary/regression test matrix guide for conversion and validation code ([#349](https://github.com/dborgards/eds-dcf-net/issues/349)) ([4a910ec](https://github.com/dborgards/eds-dcf-net/commit/4a910ec4fba408917f224de5a6c11f673f644bd4)), closes [#311](https://github.com/dborgards/eds-dcf-net/issues/311) [305/#313](https://github.com/305/eds-dcf-net/issues/313) [311/#320](https://github.com/311/eds-dcf-net/issues/320) [#332](https://github.com/dborgards/eds-dcf-net/issues/332)
* add public API compatibility pre-merge checklist ([#343](https://github.com/dborgards/eds-dcf-net/issues/343)) ([2b0b46f](https://github.com/dborgards/eds-dcf-net/commit/2b0b46f466aead3cd075c3f79a47de07de7ef793)), closes [#329](https://github.com/dborgards/eds-dcf-net/issues/329)
* **api:** document derived-type extension pattern for format-specific options ([#355](https://github.com/dborgards/eds-dcf-net/issues/355)) ([bd07c5b](https://github.com/dborgards/eds-dcf-net/commit/bd07c5bb2f0892dabb9e26dbfe9bd2cd9c1292a2)), closes [#336](https://github.com/dborgards/eds-dcf-net/issues/336)
* **contributing:** add staged deprecation and migration playbook ([#348](https://github.com/dborgards/eds-dcf-net/issues/348)) ([ee61380](https://github.com/dborgards/eds-dcf-net/commit/ee61380cadd4c5ea4d5f0edd95b79c7ad8267e01)), closes [301..#324](https://github.com/dborgards/301../issues/324) [#330](https://github.com/dborgards/eds-dcf-net/issues/330)
* **contributing:** explain semantic-release-aware change communication ([#347](https://github.com/dborgards/eds-dcf-net/issues/347)) ([a4da8ad](https://github.com/dborgards/eds-dcf-net/commit/a4da8ad7c96724c2a0660c661e398f57a9246120)), closes [#313](https://github.com/dborgards/eds-dcf-net/issues/313) [#331](https://github.com/dborgards/eds-dcf-net/issues/331)
* **utilities:** document lenient fallback semantics in ParseAccessType and ParseBoolean ([#345](https://github.com/dborgards/eds-dcf-net/issues/345)) ([03f1265](https://github.com/dborgards/eds-dcf-net/commit/03f12659c6b5f43ae31043963584333fe5f86bf7)), closes [#341](https://github.com/dborgards/eds-dcf-net/issues/341) [#336](https://github.com/dborgards/eds-dcf-net/issues/336)

## [1.9.2](https://github.com/dborgards/eds-dcf-net/compare/v1.9.1...v1.9.2) (2026-07-03)

### 🐛 Bug Fixes

* handle failed install command copies ([eab22c8](https://github.com/dborgards/eds-dcf-net/commit/eab22c8c339f59a34def9b71080ae0c60ba36a17))

### 📚 Documentation

* add product landing page ([2c20592](https://github.com/dborgards/eds-dcf-net/commit/2c205927bec0ad025a10b38b8ec47390868a06b1))
* correct round-trip fidelity claim on landing page ([f62a120](https://github.com/dborgards/eds-dcf-net/commit/f62a12031a600a4df890872bf6f51ab45c9f8f62))
* display NuGet version dynamically and correct release claims ([3e49c58](https://github.com/dborgards/eds-dcf-net/commit/3e49c58e94474041b47991c84979b61805804ca0))
* narrow round-trip claim in quick-start step ([21f8d01](https://github.com/dborgards/eds-dcf-net/commit/21f8d0151ef2ccd9b329017bc7eab36a6b748a3d))
* pick displayed version by explicit SemVer comparison ([e87ad25](https://github.com/dborgards/eds-dcf-net/commit/e87ad2551e1bf2a42a120dd7c36c9f7f72b2e133))

## [1.9.1](https://github.com/dborgards/eds-dcf-net/compare/v1.9.0...v1.9.1) (2026-07-01)

### 🐛 Bug Fixes

* **test:** address PR [#342](https://github.com/dborgards/eds-dcf-net/issues/342) review findings in clone completeness harness ([663dfec](https://github.com/dborgards/eds-dcf-net/commit/663dfec36f1497f0ef471cc47f63d596c4c2b78a))
* **test:** close clone completeness blind spot for skipped properties ([cca75c6](https://github.com/dborgards/eds-dcf-net/commit/cca75c6c27ca99149db9c595ae8689ca5c4c3066))

## [1.9.0](https://github.com/dborgards/eds-dcf-net/compare/v1.8.3...v1.9.0) (2026-06-28)

### ✨ Features

* add write validation to format entry points ([#294](https://github.com/dborgards/eds-dcf-net/issues/294)) ([#299](https://github.com/dborgards/eds-dcf-net/issues/299)) ([06787bc](https://github.com/dborgards/eds-dcf-net/commit/06787bc61a6d0200f0548d10d527642dc4476713))
* **api:** add CanOpenFileOptions overloads for EDS read methods ([#312](https://github.com/dborgards/eds-dcf-net/issues/312)) ([b22f37c](https://github.com/dborgards/eds-dcf-net/commit/b22f37c055937aeab4747169fdd8a04d0cfd5412)), closes [#304](https://github.com/dborgards/eds-dcf-net/issues/304)
* extend model validation and add optional write guard ([#291](https://github.com/dborgards/eds-dcf-net/issues/291)) ([a19f833](https://github.com/dborgards/eds-dcf-net/commit/a19f833decc2bcaa281afe9d697d825b6683b46f)), closes [#286](https://github.com/dborgards/eds-dcf-net/issues/286) [#287](https://github.com/dborgards/eds-dcf-net/issues/287)

### 🐛 Bug Fixes

* **api:** extend Obsolete attributes across the CanOpenFile facade ([#318](https://github.com/dborgards/eds-dcf-net/issues/318)) ([8855d83](https://github.com/dborgards/eds-dcf-net/commit/8855d832dd16103bebcd11cc67dc822a472e4113)), closes [#314](https://github.com/dborgards/eds-dcf-net/issues/314) [#310](https://github.com/dborgards/eds-dcf-net/issues/310)
* **ci:** derive SPDX SBOM from CycloneDX instead of GitHub graph ([#278](https://github.com/dborgards/eds-dcf-net/issues/278)) ([ef33eb3](https://github.com/dborgards/eds-dcf-net/commit/ef33eb30c571c346d0b8b0f701147b385198b5e9)), closes [#276](https://github.com/dborgards/eds-dcf-net/issues/276)
* **ci:** populate CycloneDX root component metadata via template ([#275](https://github.com/dborgards/eds-dcf-net/issues/275)) ([6ab8f25](https://github.com/dborgards/eds-dcf-net/commit/6ab8f25115745ff146cc0ffbd16cf1678dbbeffe)), closes [#274](https://github.com/dborgards/eds-dcf-net/issues/274)
* **ci:** prune orphan components and assert CycloneDX completeness ([#277](https://github.com/dborgards/eds-dcf-net/issues/277)) ([92eb5ee](https://github.com/dborgards/eds-dcf-net/commit/92eb5eedd75c1d24241cfad1e0440bc510b01706)), closes [#274](https://github.com/dborgards/eds-dcf-net/issues/274)
* **deps:** pin patched undici versions via npm overrides ([#282](https://github.com/dborgards/eds-dcf-net/issues/282)) ([ae911ac](https://github.com/dborgards/eds-dcf-net/commit/ae911ac714d95e224d3e968b4f5d909e67817dd8))
* **deps:** sync package-lock.json with undici v7 overrides ([#284](https://github.com/dborgards/eds-dcf-net/issues/284)) ([f9849e4](https://github.com/dborgards/eds-dcf-net/commit/f9849e4b703b082fbdf15d032a47add09e271ef5)), closes [#283](https://github.com/dborgards/eds-dcf-net/issues/283)
* **eds:** clamp ConvertToDcf FileRevision increment at 255 ([#320](https://github.com/dborgards/eds-dcf-net/issues/320)) ([702e3f8](https://github.com/dborgards/eds-dcf-net/commit/702e3f8b36241167a9bd537a2214b519bf8fdcbb)), closes [#311](https://github.com/dborgards/eds-dcf-net/issues/311)
* migrate non-test callers to CanOpenFile format entry points ([#323](https://github.com/dborgards/eds-dcf-net/issues/323)) ([9b3e10c](https://github.com/dborgards/eds-dcf-net/commit/9b3e10c3e1e453906b02ddf70265f0974ff21546)), closes [#322](https://github.com/dborgards/eds-dcf-net/issues/322)
* restore binary-compatible Write* overloads on format entry points ([#302](https://github.com/dborgards/eds-dcf-net/issues/302)) ([8ca3475](https://github.com/dborgards/eds-dcf-net/commit/8ca3475e131a90d0900ccccddae705afbc1c74fa)), closes [#299](https://github.com/dborgards/eds-dcf-net/issues/299) [#300](https://github.com/dborgards/eds-dcf-net/issues/300)

### ⚡ Performance Improvements

* **validation:** remove unnecessary sorting on validator hot path ([#317](https://github.com/dborgards/eds-dcf-net/issues/317)) ([86033aa](https://github.com/dborgards/eds-dcf-net/commit/86033aa5a6d56faf2debb73f92c396a1a1ff7299)), closes [#309](https://github.com/dborgards/eds-dcf-net/issues/309)

### 📚 Documentation

* update examples to canonical CanOpenFile format entry points ([#325](https://github.com/dborgards/eds-dcf-net/issues/325)) ([aad82de](https://github.com/dborgards/eds-dcf-net/commit/aad82de4e8ddf38527cfc4885c8ce4a09aacd9b3))
* use DateTime.UtcNow in examples for library consistency ([#290](https://github.com/dborgards/eds-dcf-net/issues/290)) ([6ad8858](https://github.com/dborgards/eds-dcf-net/commit/6ad8858fe5f196353b57e84ce95f14d7402fb36a)), closes [#289](https://github.com/dborgards/eds-dcf-net/issues/289)

## [1.8.3](https://github.com/dborgards/eds-dcf-net/compare/v1.8.2...v1.8.3) (2026-06-13)

### 🐛 Bug Fixes

* **ci:** add LICENSE to package ([#244](https://github.com/dborgards/eds-dcf-net/issues/244)) ([22f505e](https://github.com/dborgards/eds-dcf-net/commit/22f505e6323dd9f890c98b8ba94fcb64f7880e86))
* **ci:** enabling better cyclonedx sbom ([#243](https://github.com/dborgards/eds-dcf-net/issues/243)) ([2858926](https://github.com/dborgards/eds-dcf-net/commit/2858926c12b28c0a02c671ba6ffd90cfe14309d0))
* **ci:** enhance cyclonedx sbom ([#242](https://github.com/dborgards/eds-dcf-net/issues/242)) ([3f7a239](https://github.com/dborgards/eds-dcf-net/commit/3f7a239ffd13abdbeac78b5bcae7be64d762732e))
* **ci:** harden CycloneDX SBOM generation in publish script ([#240](https://github.com/dborgards/eds-dcf-net/issues/240)) ([45f1af6](https://github.com/dborgards/eds-dcf-net/commit/45f1af6708ac3ce11eb39fd648fa9a5d67b42902))
* clarify best-effort SBOM release steps ([#267](https://github.com/dborgards/eds-dcf-net/issues/267)) ([4429611](https://github.com/dborgards/eds-dcf-net/commit/4429611b27a50ac192c5c3c4028c9c90cb5f4aea))
* **deps:** bump bundled npm to 11.16.0 to patch transitive advisories ([#256](https://github.com/dborgards/eds-dcf-net/issues/256)) ([881b0a8](https://github.com/dborgards/eds-dcf-net/commit/881b0a80e258daff6dd9d8f717bef48e7d617ad6))

### 📚 Documentation

* add release tooling advisory triage ([#270](https://github.com/dborgards/eds-dcf-net/issues/270)) ([eb76482](https://github.com/dborgards/eds-dcf-net/commit/eb76482e4fabefd3e52099ca87b0caea042350ba))

## [1.8.2](https://github.com/dborgards/eds-dcf-net/compare/v1.8.1...v1.8.2) (2026-05-02)

### 🐛 Bug Fixes

* deep-clone ApplicationProcess in EdsToDcf ([#231](https://github.com/dborgards/eds-dcf-net/issues/231)) ([65f5f3f](https://github.com/dborgards/eds-dcf-net/commit/65f5f3f7f1fe99b9ac9516fd3dd0eb3ae01f24d7))

## [1.8.1](https://github.com/dborgards/eds-dcf-net/compare/v1.8.0...v1.8.1) (2026-03-09)

### 🐛 Bug Fixes

* prevent EDS read hang on max sub index ([#199](https://github.com/dborgards/eds-dcf-net/issues/199)) ([8ba4082](https://github.com/dborgards/eds-dcf-net/commit/8ba40827f86ab97aabff3fcaac9dc20f32834842))

## [1.8.0](https://github.com/dborgards/eds-dcf-net/compare/v1.7.1...v1.8.0) (2026-03-07)

### ✨ Features

* Add model validation for CANopen constraints ([#173](https://github.com/dborgards/eds-dcf-net/issues/173)) ([6d24f89](https://github.com/dborgards/eds-dcf-net/commit/6d24f8981e8f320ab7fedec17a9b7896ba046c26)), closes [#118](https://github.com/dborgards/eds-dcf-net/issues/118)
* add stream-based read/write APIs ([#174](https://github.com/dborgards/eds-dcf-net/issues/174)) ([9b33d79](https://github.com/dborgards/eds-dcf-net/commit/9b33d79d9e141c4596ba94cd256c2f8f30fa3926)), closes [#120](https://github.com/dborgards/eds-dcf-net/issues/120) [#120](https://github.com/dborgards/eds-dcf-net/issues/120) [#120](https://github.com/dborgards/eds-dcf-net/issues/120) [#120](https://github.com/dborgards/eds-dcf-net/issues/120) [#120](https://github.com/dborgards/eds-dcf-net/issues/120) [#120](https://github.com/dborgards/eds-dcf-net/issues/120) [#120](https://github.com/dborgards/eds-dcf-net/issues/120) [#120](https://github.com/dborgards/eds-dcf-net/issues/120) [#120](https://github.com/dborgards/eds-dcf-net/issues/120) [#120](https://github.com/dborgards/eds-dcf-net/issues/120) [#120](https://github.com/dborgards/eds-dcf-net/issues/120) [#120](https://github.com/dborgards/eds-dcf-net/issues/120) [#120](https://github.com/dborgards/eds-dcf-net/issues/120) [#120](https://github.com/dborgards/eds-dcf-net/issues/120) [#180](https://github.com/dborgards/eds-dcf-net/issues/180)
* improve EdsToDcf time source testability ([#185](https://github.com/dborgards/eds-dcf-net/issues/185)) ([4d22237](https://github.com/dborgards/eds-dcf-net/commit/4d22237c756c0c66425c833ca0f05378b25bcb60)), closes [#115](https://github.com/dborgards/eds-dcf-net/issues/115)
* make parser input size limits configurable ([#170](https://github.com/dborgards/eds-dcf-net/issues/170)) ([75f0978](https://github.com/dborgards/eds-dcf-net/commit/75f0978f11472ba304df02a0f7d090bc3dc2dc70))

### 🐛 Bug Fixes

* address Copilot review comments on PR [#197](https://github.com/dborgards/eds-dcf-net/issues/197) ([#198](https://github.com/dborgards/eds-dcf-net/issues/198)) ([cb3a371](https://github.com/dborgards/eds-dcf-net/commit/cb3a37110045c4565eb76abda9fe502fdea5d565))
* improve invalid numeric literal error context ([#158](https://github.com/dborgards/eds-dcf-net/issues/158)) ([c57646d](https://github.com/dborgards/eds-dcf-net/commit/c57646d82f642930f8c17e9f9cadebef00e6a2ab))
* reject NodeId 0 in DCF model validation ([#182](https://github.com/dborgards/eds-dcf-net/issues/182)) ([11c1a7c](https://github.com/dborgards/eds-dcf-net/commit/11c1a7c756105eeb34219f20d45e887bbe520b3f))
* remove accidental .claude worktree gitlink ([c456703](https://github.com/dborgards/eds-dcf-net/commit/c456703b34239503b1443556d46dac4ba0326363))

### 📚 Documentation

* clarify UTF-8 no-BOM writer policy and interoperability ([#187](https://github.com/dborgards/eds-dcf-net/issues/187)) ([9ece6bb](https://github.com/dborgards/eds-dcf-net/commit/9ece6bb6d9e84511125629e51efa4b47c2bf3579)), closes [#130](https://github.com/dborgards/eds-dcf-net/issues/130)

## [1.7.1](https://github.com/dborgards/eds-dcf-net/compare/v1.7.0...v1.7.1) (2026-03-04)

### 🐛 Bug Fixes

* harden $NODEID formula suffix handling ([7ccc151](https://github.com/dborgards/eds-dcf-net/commit/7ccc15110c6f29a8e71c4bdca3fdc9cee4dc7d73))
* preserve DynamicChannels and Tools in EdsToDcf ([831ae83](https://github.com/dborgards/eds-dcf-net/commit/831ae835c30dfcd91e5b5ce2b566e0ed7af0b5e4))

## [1.7.0](https://github.com/dborgards/eds-dcf-net/compare/v1.6.1...v1.7.0) (2026-02-28)

### ✨ Features

* **io:** add async read/write APIs for CANopen files ([#94](https://github.com/dborgards/eds-dcf-net/issues/94)) ([96979db](https://github.com/dborgards/eds-dcf-net/commit/96979db840fc796ccd8c1e6351421bbec4cfe62c))

### 🐛 Bug Fixes

* align release auth and sync XML read behavior ([#96](https://github.com/dborgards/eds-dcf-net/issues/96)) ([729b0b5](https://github.com/dborgards/eds-dcf-net/commit/729b0b53f5b3e56ea08503b74dae3c10a76cd03c))
* harden XML parser inputs and release token handling ([#90](https://github.com/dborgards/eds-dcf-net/issues/90)) ([a2bdb00](https://github.com/dborgards/eds-dcf-net/commit/a2bdb005074bdade8986023106d3f246c5e58a69))
* reduce semantic-release checkout token exposure ([#91](https://github.com/dborgards/eds-dcf-net/issues/91)) ([6ba7c9b](https://github.com/dborgards/eds-dcf-net/commit/6ba7c9bdacd894628653ca26e06f2799c56ed7f0))

## [1.6.1](https://github.com/dborgards/eds-dcf-net/compare/v1.6.0...v1.6.1) (2026-02-28)

### 🐛 Bug Fixes

* restrict Polyfill IncludeAssets to compile/build/analyzers ([#85](https://github.com/dborgards/eds-dcf-net/issues/85)) ([03d362a](https://github.com/dborgards/eds-dcf-net/commit/03d362a3e8d2eecebad65e4780229570a7c9d374))

## [1.6.0](https://github.com/dborgards/eds-dcf-net/compare/v1.5.0...v1.6.0) (2026-02-28)

### ✨ Features

* add EDS writer API with tests and docs ([#78](https://github.com/dborgards/eds-dcf-net/issues/78)) ([a89f381](https://github.com/dborgards/eds-dcf-net/commit/a89f3812aceab09022f18af69a2e0e670c6fdcea))

## [1.5.0](https://github.com/dborgards/eds-dcf-net/compare/v1.4.8...v1.5.0) (2026-02-26)

### ⚠ BREAKING CHANGES

* replace ApplicationProcessXml with fully typed ApplicationProcess model (#69)

### ✨ Features

* add XDD/XDC support (CiA 311) ([#63](https://github.com/dborgards/eds-dcf-net/issues/63)) ([2f68ed3](https://github.com/dborgards/eds-dcf-net/commit/2f68ed395d8a2a0947c8b0b6ff7cdbe254f192c0))
* replace ApplicationProcessXml with fully typed ApplicationProcess model ([#69](https://github.com/dborgards/eds-dcf-net/issues/69)) ([0e06378](https://github.com/dborgards/eds-dcf-net/commit/0e063781ff3f949bee8ac1537a0d7962729e86b9))

### 🐛 Bug Fixes

* **ci:** stabilize codecov head report uploads ([#67](https://github.com/dborgards/eds-dcf-net/issues/67)) ([9fd0f85](https://github.com/dborgards/eds-dcf-net/commit/9fd0f851fbd1bc447ed2b85c6a715b736d5bf95d))
* restore BuildDocument extension hook and add nodeID range validation ([#64](https://github.com/dborgards/eds-dcf-net/issues/64)) ([1a83097](https://github.com/dborgards/eds-dcf-net/commit/1a83097d818df89b7b737984543c233b13f84bd0))

### 📚 Documentation

* align readme and architecture with current format support ([#65](https://github.com/dborgards/eds-dcf-net/issues/65)) ([e864566](https://github.com/dborgards/eds-dcf-net/commit/e864566621fee2d747e625582bb92e64792697fe))
* update docs for typed ApplicationProcess model (CiA 311 §6.4.5) ([#71](https://github.com/dborgards/eds-dcf-net/issues/71)) ([7c18451](https://github.com/dborgards/eds-dcf-net/commit/7c184514266fdc42d7b87e1861fa05ae29f53914))

## [1.4.8](https://github.com/dborgards/eds-dcf-net/compare/v1.4.7...v1.4.8) (2026-02-21)

### 🐛 Bug Fixes

* harden node id and $NODEID formula validation ([#55](https://github.com/dborgards/eds-dcf-net/issues/55)) ([43163f2](https://github.com/dborgards/eds-dcf-net/commit/43163f2876630920d8f9efaf191f48e93c822b1a))

### 📚 Documentation

* add AccessType compatibility note and remove version drift hint ([#58](https://github.com/dborgards/eds-dcf-net/issues/58)) ([1d9ad04](https://github.com/dborgards/eds-dcf-net/commit/1d9ad0411982e63c1abf9d51672105a3ce3a8c50))
* align docs with current encoding and dependency/version state ([#57](https://github.com/dborgards/eds-dcf-net/issues/57)) ([84c410b](https://github.com/dborgards/eds-dcf-net/commit/84c410b7ba844d42677588ad635897f0156e378a))

## [1.4.7](https://github.com/dborgards/eds-dcf-net/compare/v1.4.6...v1.4.7) (2026-02-21)

### 🐛 Bug Fixes

* address Copilot review comments on release PR [#52](https://github.com/dborgards/eds-dcf-net/issues/52) ([#53](https://github.com/dborgards/eds-dcf-net/issues/53)) ([c92e533](https://github.com/dborgards/eds-dcf-net/commit/c92e53352ed49c0f1dc10f439cbea0ab393d893a))

### 📚 Documentation

* introduce develop branch workflow and contributing guide ([#48](https://github.com/dborgards/eds-dcf-net/issues/48)) ([3cb45f1](https://github.com/dborgards/eds-dcf-net/commit/3cb45f1cb205589bf483b6a91849f0c19452b6e6))
* **parser:** document why FileInfo is optional and DeviceInfo is mandatory ([#49](https://github.com/dborgards/eds-dcf-net/issues/49)) ([b598a11](https://github.com/dborgards/eds-dcf-net/commit/b598a112ae584dc93c6f69000381cbf2b49cbd9f))

## [1.4.6](https://github.com/dborgards/eds-dcf-net/compare/v1.4.5...v1.4.6) (2026-02-21)

### 🐛 Bug Fixes

* guard IniParser against oversized input and stream file reads ([#45](https://github.com/dborgards/eds-dcf-net/issues/45)) ([ecedf58](https://github.com/dborgards/eds-dcf-net/commit/ecedf5872d75840a3b7ee4e374de90b94bfea054))

## [1.4.5](https://github.com/dborgards/eds-dcf-net/compare/v1.4.4...v1.4.5) (2026-02-21)

### 🐛 Bug Fixes

* return bool from SetParameterValue instead of silently ignoring missing keys ([#44](https://github.com/dborgards/eds-dcf-net/issues/44)) ([cb963bf](https://github.com/dborgards/eds-dcf-net/commit/cb963bf17e623a0e97fb5d44e0b1ad6f54638f39))

## [1.4.4](https://github.com/dborgards/eds-dcf-net/compare/v1.4.3...v1.4.4) (2026-02-21)

### 🐛 Bug Fixes

* use UTF-8 encoding in DcfWriter and CpjWriter instead of ASCII ([#43](https://github.com/dborgards/eds-dcf-net/issues/43)) ([e8114c9](https://github.com/dborgards/eds-dcf-net/commit/e8114c9f9f2109b5701b0c4f691d1d211b846a16))

## [1.4.3](https://github.com/dborgards/eds-dcf-net/compare/v1.4.2...v1.4.3) (2026-02-21)

### 🐛 Bug Fixes

* detect overflow and underflow in $NODEID formula evaluation ([#42](https://github.com/dborgards/eds-dcf-net/issues/42)) ([d601e98](https://github.com/dborgards/eds-dcf-net/commit/d601e986397647d1fb7968fe370a2edcb79a514c))

## [1.4.2](https://github.com/dborgards/eds-dcf-net/compare/v1.4.1...v1.4.2) (2026-02-21)

### 🐛 Bug Fixes

* wrap FormatException and OverflowException in ValueConverter as EdsParseException ([#41](https://github.com/dborgards/eds-dcf-net/issues/41)) ([68e27a6](https://github.com/dborgards/eds-dcf-net/commit/68e27a63f29fd7cb2c23ca6e1649447001e175ab))

## [1.4.1](https://github.com/dborgards/eds-dcf-net/compare/v1.4.0...v1.4.1) (2026-02-20)

### 🐛 Bug Fixes

* deep copy all shared objects in EdsToDcf to prevent mutation leaks ([#38](https://github.com/dborgards/eds-dcf-net/issues/38)) ([1fea039](https://github.com/dborgards/eds-dcf-net/commit/1fea0397e15ed31bb44dfd1017c7e9e9cd403fc7))

### 📚 Documentation

* add SECURITY.md with vulnerability reporting policy ([#37](https://github.com/dborgards/eds-dcf-net/issues/37)) ([3951635](https://github.com/dborgards/eds-dcf-net/commit/3951635ba15f69c4ac6d7d7c9eef9adde4e51584))

## [1.4.0](https://github.com/dborgards/eds-dcf-net/compare/v1.3.1...v1.4.0) (2026-02-16)


### ✨ Features

* add CiA 306-3 nodelist project (.cpj) support ([#21](https://github.com/dborgards/eds-dcf-net/issues/21)) ([94115e0](https://github.com/dborgards/eds-dcf-net/commit/94115e01e2d06439e5c40581a5119d7d1b7c37a5))


### 📚 Documentation

* add Tech Stack Canvas for EdsDcfNet ([#20](https://github.com/dborgards/eds-dcf-net/issues/20)) ([ad4a040](https://github.com/dborgards/eds-dcf-net/commit/ad4a0405b56fbe8c2833ae8134a83cfa18a7a7ca))

## [1.3.1](https://github.com/dborgards/eds-dcf-net/compare/v1.3.0...v1.3.1) (2026-02-15)


### 🐛 Bug Fixes

* handle all CiA DS 306 object types (NULL, DOMAIN, DEFTYPE, DEFSTRUCT) ([#19](https://github.com/dborgards/eds-dcf-net/issues/19)) ([3a70151](https://github.com/dborgards/eds-dcf-net/commit/3a70151f23f7e78f818cc82f42e5176708c71ee3))

## [1.3.0](https://github.com/dborgards/eds-dcf-net/compare/v1.2.0...v1.3.0) (2026-02-15)


### ✨ Features

* add structured parsing for DynamicChannels and Tools (CiA 306-3) ([#17](https://github.com/dborgards/eds-dcf-net/issues/17)) ([601c4ce](https://github.com/dborgards/eds-dcf-net/commit/601c4ce90ec96d55db7ecedc874ccd93ba92c236))

## [1.2.0](https://github.com/dborgards/eds-dcf-net/compare/v1.1.0...v1.2.0) (2026-02-15)


### ✨ Features

* add reference designators (CiA 306-1 v1.4 Phase 2) ([#16](https://github.com/dborgards/eds-dcf-net/issues/16)) ([d77bc4f](https://github.com/dborgards/eds-dcf-net/commit/d77bc4f37647cbca4876bf3249e34debad40c3ff))

## [1.1.0](https://github.com/dborgards/eds-dcf-net/compare/v1.0.0...v1.1.0) (2026-02-15)


### ✨ Features

* add CANopen Safety support (CiA 306-1 v1.4) ([#13](https://github.com/dborgards/eds-dcf-net/issues/13)) ([a50fc40](https://github.com/dborgards/eds-dcf-net/commit/a50fc40b28e3bba7de9c67bfa8788d4627691d50))


### 📚 Documentation

* update README to reflect CiA DS 306 v1.4 support ([#15](https://github.com/dborgards/eds-dcf-net/issues/15)) ([74e4d5a](https://github.com/dborgards/eds-dcf-net/commit/74e4d5abc4bd8d58d03bae2f8d2643f698e50aaa))

## 1.0.0 (2026-02-14)


### 🐛 Bug Fixes

* **parser:** use invariant culture for date and number formatting and… ([#3](https://github.com/dborgards/eds-dcf-net/issues/3)) ([25e9d1f](https://github.com/dborgards/eds-dcf-net/commit/25e9d1fcac50276cad28932640d33e0371139701))
