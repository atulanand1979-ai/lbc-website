// Eleventy is used only to stamp the shared header/footer layout into plain HTML pages.
export default function (eleventyConfig) {
  eleventyConfig.addPassthroughCopy({ "src/css": "css", "src/js": "js", "src/img": "img" });
  eleventyConfig.addPassthroughCopy({ "src/staticwebapp.config.json": "staticwebapp.config.json" });
  eleventyConfig.addPassthroughCopy({ "src/robots.txt": "robots.txt" });

  // SITE_ENV=live is set by the Live deploy. Anything else gets a test site banner and noindex: DEV when set (Dev deploy), LOCAL when not set.
  // Live also stays noindex until launch day, when LIVE_LAUNCHED=true is set in GitHub.
  const isLive = process.env.SITE_ENV === "live";
  eleventyConfig.addGlobalData("isLive", isLive);
  eleventyConfig.addGlobalData("envName", process.env.SITE_ENV ? "DEV" : "LOCAL");
  eleventyConfig.addGlobalData("isIndexable", isLive && process.env.LIVE_LAUNCHED === "true");

  eleventyConfig.addFilter("year", () => new Date().getFullYear());

  return {
    dir: { input: "src", includes: "_includes", data: "_data", output: "_site" },
    htmlTemplateEngine: "njk",
    templateFormats: ["html", "njk", "md"],
  };
}
