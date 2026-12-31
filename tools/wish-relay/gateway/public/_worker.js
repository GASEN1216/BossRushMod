// Forward only the fountain API. The service binding stays inside Cloudflare.
export default {
  fetch(request, env) {
    const url = new URL(request.url);
    if (url.search || !["/v1/health", "/v1/check", "/v1/wishes"].includes(url.pathname)) {
      return new Response(null, { status: 404 });
    }
    return env.WISH.fetch(request);
  }
};
