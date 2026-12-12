import { open } from "/browser/Jeopardy.Client.mjs";

const app = await open();
app.start(location.origin);
document.documentElement.dataset.ready = "true";
