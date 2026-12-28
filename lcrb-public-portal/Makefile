# Public portal: run and test its services locally. Run from this folder.
# Frontend: frontend/ (details in docs/frontend-developer-guide.md)
# Backend: backend/ (details in docs/backend-developer-guide.md)

PUBLIC_FE_DIR ?= frontend
PUBLIC_FE_COMPOSE ?= docker compose -f $(PUBLIC_FE_DIR)/docker-compose.yml
PUBLIC_BE_DIR ?= backend
PUBLIC_BE_COMPOSE ?= docker compose -f $(PUBLIC_BE_DIR)/docker-compose.yml

.PHONY: public-fe-install public-fe-client public-fe-dev public-fe-lint public-fe-test public-fe-e2e public-fe-e2e-sandbox public-fe-dev-up public-fe-up public-fe-down
.PHONY: public-be-build public-be-format public-be-test public-be-contract public-be-dev public-be-dev-up public-be-up public-be-down
.PHONY: public-scan

## public frontend: install dependencies (pnpm 12, pinned by packageManager)
public-fe-install:
	cd $(PUBLIC_FE_DIR) && pnpm install --frozen-lockfile

## public frontend: generate the API client from contracts/portal-api-v1.json. Run after each contract change
public-fe-client:
	cd $(PUBLIC_FE_DIR) && pnpm api:generate

## public frontend dev mode: ng serve on 4220 (/api goes to the backend on 5200)
public-fe-dev:
	cd $(PUBLIC_FE_DIR) && pnpm dev

## public frontend dev mode in a container with live reload (PUBLIC_FE_DEV_PORT, default 4220), with the backend behind /api
public-fe-dev-up:
	$(PUBLIC_FE_COMPOSE) --profile dev up -d --wait dev

## public frontend: ESLint, including the layer rules
public-fe-lint:
	cd $(PUBLIC_FE_DIR) && pnpm lint

## public frontend: lint, unit tests, production build, then the import-boundary check
public-fe-test:
	cd $(PUBLIC_FE_DIR) && pnpm lint && pnpm test && pnpm build && pnpm test:tools

## public frontend: Playwright smoke tests in a container against the nginx container and the backend
public-fe-e2e:
	$(PUBLIC_FE_COMPOSE) --profile test run --rm --build playwright

## public frontend: the same Playwright tests against a build served under /lcrb-sandbox/, as behind the gov proxy
public-fe-e2e-sandbox:
	$(PUBLIC_FE_COMPOSE) build --build-arg BASE_HREF=/lcrb-sandbox/ web
	BASE_URL=http://web:8080/lcrb-sandbox/ $(PUBLIC_FE_COMPOSE) --profile test run --rm playwright

## public frontend: build and start the nginx container (PUBLIC_FE_PORT, default 8100), with the backend behind /api
public-fe-up:
	$(PUBLIC_FE_COMPOSE) up -d --build --wait web

## public frontend: stop its containers
public-fe-down:
	$(PUBLIC_FE_COMPOSE) --profile dev --profile test down

## public backend: build the solution (warnings are errors)
public-be-build:
	cd $(PUBLIC_BE_DIR) && dotnet build Portal.slnx

## public backend: format all files with CSharpier
public-be-format:
	cd $(PUBLIC_BE_DIR) && dotnet tool restore && dotnet csharpier format .

## public backend: CSharpier check, build, then run all test projects, including the architecture tests
public-be-test:
	cd $(PUBLIC_BE_DIR) && dotnet tool restore && dotnet csharpier check . && dotnet test --solution Portal.slnx

## public backend: write contracts/portal-api-v1.json from the code. Run after each endpoint change
public-be-contract:
	cd $(PUBLIC_BE_DIR) && UPDATE_CONTRACT=true dotnet test --project tests/Portal.ContractTests

## public backend dev mode: dotnet run on 5200 in Development
public-be-dev:
	cd $(PUBLIC_BE_DIR) && dotnet run --project src/Portal.Host

## public backend dev mode in a container with live reload (PUBLIC_BE_DEV_PORT, default 8210)
public-be-dev-up:
	$(PUBLIC_BE_COMPOSE) --profile dev up -d --wait dev

## public backend: build and start the container (PUBLIC_BE_PORT, default 8200)
public-be-up:
	$(PUBLIC_BE_COMPOSE) up -d --build --wait api

## public backend: stop its containers
public-be-down:
	$(PUBLIC_BE_COMPOSE) --profile dev down

## public portal: show known vulnerabilities in the frontend and backend packages; fails on high or critical
public-scan:
	bash build/scan-packages.sh
