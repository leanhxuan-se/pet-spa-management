### Building and running your application

When you're ready, start your application by running:
`docker compose up --build`.

Your application will be available at http://localhost:5052 (Swagger UI: http://localhost:5052/swagger).
Copy `.env.example` to `.env` and set `POSTGRES_PASSWORD` and `JWT_SIGNING_KEY` first.
The `migrate` container applies the migrations of all six modules before the API starts.

To enable AI service suggestions, set `GEMINI_API_KEY` in `.env`. Leave it empty to
run without them; only `POST /api/services/suggestions` then returns 503.

### Deploying your application to the cloud

Set `ASPNETCORE_ENVIRONMENT=Production` and the other settings listed in the
[Azure section of the README](README.md#cấu-hình-trên-azure-app-service).

Then, build your image, e.g.: `docker build -t myapp .`.
If your cloud uses a different CPU architecture than your development
machine (e.g., you are on a Mac M1 and your cloud provider is amd64),
you'll want to build the image for that platform, e.g.:
`docker build --platform=linux/amd64 -t myapp .`.

Then, push it to your registry, e.g. `docker push myregistry.com/myapp`.

Consult Docker's [getting started](https://docs.docker.com/go/get-started-sharing/)
docs for more detail on building and pushing.

### References
* [Docker's .NET guide](https://docs.docker.com/language/dotnet/)
* The [dotnet-docker](https://github.com/dotnet/dotnet-docker/tree/main/samples)
  repository has many relevant samples and docs.